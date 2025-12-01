using System.Text.Json;
using EGFlow.Layout.Services;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;

namespace EGFlow.Layout.Services;

/// <summary>
/// NEW ARCHITECTURE: Generates PDFs from JSON + template
/// </summary>
public interface IDocGeneratorProcessor
{
    Task ProcessPdfGenerationAsync(PdfGenerationMessage message, CancellationToken cancellationToken);
}

public class DocGeneratorProcessor : IDocGeneratorProcessor
{
    private readonly ILogger<DocGeneratorProcessor> _logger;
    private readonly IBlobStorageService _blobService;
    private readonly IQueueService _queueService;
    private readonly ITemplateEngine _templateEngine;
    private readonly IPdfGeneratorService _pdfGenerator;
    private readonly Dictionary<string, string> _templateCache = new();
    
    public DocGeneratorProcessor(
        ILogger<DocGeneratorProcessor> logger,
        IBlobStorageService blobService,
        IQueueService queueService,
        ITemplateEngine templateEngine,
        IPdfGeneratorService pdfGenerator)
    {
        _logger = logger;
        _blobService = blobService;
        _queueService = queueService;
        _templateEngine = templateEngine;
        _pdfGenerator = pdfGenerator;
    }
    
    public async Task ProcessPdfGenerationAsync(PdfGenerationMessage message, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Generating PDF for item {ItemId} from batch {BatchId}", 
            message.ItemId, message.BatchId);
        
        try
        {
            // 1. Download JSON from blob
            var documentsContainer = ContainerHelper.GetDocumentsContainer(message.OrgId, message.Year);
            var jsonPath = $"batch-items/{message.BatchId}/jsons/{message.ItemId}.json";
            
            _logger.LogInformation("Downloading item JSON from {Path}", jsonPath);
            var jsonContent = await _blobService.DownloadAsStringAsync(documentsContainer, jsonPath);
            
            // 2. Deserialize invoice item
            var invoiceItem = JsonSerializer.Deserialize<InvoiceItem>(jsonContent, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            
            if (invoiceItem == null)
            {
                throw new InvalidOperationException($"Failed to deserialize invoice item {message.ItemId}");
            }
            
            _logger.LogInformation("Processing invoice {InvoiceNumber} with template {Template}", 
                invoiceItem.InvoiceNumber, message.TemplateName);
            
            // 3. Load template
            var templateContent = await LoadTemplateAsync(message.OrgId, message.TemplateName);
            
            // 4. Convert InvoiceItem to a format Handlebars can use (with hyphenated property names)
            // Re-serialize to JSON and deserialize as Dictionary to preserve JsonPropertyName attributes
            // This also properly handles the JsonElement Data field for nested access in templates
            var jsonForTemplate = JsonSerializer.Serialize(invoiceItem, new JsonSerializerOptions
            {
                WriteIndented = false
                // No naming policy - use JsonPropertyName attributes from the model
            });
            
            _logger.LogInformation("Serialized template data: {Json}", jsonForTemplate.Substring(0, Math.Min(500, jsonForTemplate.Length)));
            
            // Deserialize as JsonDocument first, then convert to object to handle JsonElement properly
            using var doc = JsonDocument.Parse(jsonForTemplate);
            var templateData = JsonSerializer.Deserialize<Dictionary<string, object>>(doc.RootElement.GetRawText());
            
            if (templateData == null)
            {
                throw new InvalidOperationException("Failed to prepare template data");
            }
            
            _logger.LogInformation("Prepared template data with {Count} properties", templateData.Count);
            
            // 5. Render HTML from template using invoice data
            var html = await _templateEngine.RenderAsync(templateContent, templateData);
            
            _logger.LogInformation("Rendered HTML ({Length} characters)", html.Length);
            
            // 5. Save HTML (optional, for debugging/archival)
            var htmlPath = $"batch-items/{message.BatchId}/html/{message.ItemId}.html";
            await _blobService.UploadAsync(documentsContainer, htmlPath, html);
            
            // 6. Generate PDF from HTML
            var pdfBytes = await _pdfGenerator.GeneratePdfAsync(html);
            
            _logger.LogInformation("Generated PDF ({Size} bytes)", pdfBytes.Length);
            
            // 7. Save PDF
            var pdfPath = $"batch-items/{message.BatchId}/pdf/{message.ItemId}.pdf";
            await _blobService.UploadAsync(documentsContainer, pdfPath, pdfBytes);
            
            _logger.LogInformation("Saved PDF to {Container}/{Path}", documentsContainer, pdfPath);
            
            // 8. Queue for delivery
            await _queueService.SendMessageAsync(QueueNames.DeliveryQueue, new DeliveryMessage
            {
                BatchId = message.BatchId,
                ItemId = message.ItemId,
                OrgId = message.OrgId,
                PdfBlobPath = $"{documentsContainer}/{pdfPath}",
                JsonBlobPath = $"{documentsContainer}/{jsonPath}",
                PreferredDistribution = invoiceItem.PreferredDistribution,
                Year = message.Year,
                RecipientEmail = invoiceItem.RecipientEmail,
                RecipientPhone = invoiceItem.RecipientPhone,
                InvoiceAmount = invoiceItem.InvoiceAmount,
                InvoiceCurrency = invoiceItem.InvoiceCurrency
            });
            
            _logger.LogInformation("Item {ItemId} queued for delivery via {Channel}", 
                message.ItemId, invoiceItem.PreferredDistribution);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating PDF for item {ItemId}", message.ItemId);
            
            // Check retry count
            message.AttemptCount++;
            message.LastAttemptAt = DateTime.UtcNow;
            message.LastError = ex.Message;
            
            if (message.AttemptCount >= QueueNames.MaxRetryAttempts)
            {
                _logger.LogError("Max retries exceeded for item {ItemId}, moving to poison queue", message.ItemId);
                await _queueService.SendMessageAsync(QueueNames.PdfGenerationPoisonQueue, message);
            }
            else
            {
                var retryDelay = QueueNames.RetryDelays[message.AttemptCount - 1];
                _logger.LogWarning("Retry {Attempt}/{Max} for item {ItemId} after {Delay}", 
                    message.AttemptCount, QueueNames.MaxRetryAttempts, message.ItemId, retryDelay);
                
                await Task.Delay(retryDelay, cancellationToken);
                await _queueService.SendMessageAsync(QueueNames.PdfGenerationQueue, message);
            }
            
            throw;
        }
    }
    
    private async Task<string> LoadTemplateAsync(string orgId, string templateName)
    {
        // Check cache first
        var cacheKey = $"{orgId}:{templateName}";
        if (_templateCache.TryGetValue(cacheKey, out var cachedTemplate))
        {
            _logger.LogInformation("Using cached template: {TemplateName}", templateName);
            return cachedTemplate;
        }
        
        string templateContent;
        
        // Try to load from organization's blob storage first
        try
        {
            var dataContainer = ContainerHelper.GetDataContainer(orgId);
            var templatePath = $"templates/{templateName}";
            
            if (await _blobService.ExistsAsync(dataContainer, templatePath))
            {
                _logger.LogInformation("Loading custom template from blob: {OrgId}/{Path}", orgId, templatePath);
                templateContent = await _blobService.DownloadAsStringAsync(dataContainer, templatePath);
                
                _templateCache[cacheKey] = templateContent;
                return templateContent;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not load custom template from blob, trying codebase");
        }
        
        // Fall back to templates in codebase
        var codebaseTemplatePath = Path.Combine(AppContext.BaseDirectory, "Templates", templateName);
        
        // Try with .hbs extension if not specified
        if (!File.Exists(codebaseTemplatePath) && !templateName.EndsWith(".hbs") && !templateName.EndsWith(".html"))
        {
            codebaseTemplatePath = Path.Combine(AppContext.BaseDirectory, "Templates", $"{Path.GetFileNameWithoutExtension(templateName)}.hbs");
        }
        
        if (!File.Exists(codebaseTemplatePath))
        {
            _logger.LogError("Template file not found: {TemplateName}", templateName);
            throw new FileNotFoundException($"Template not found: {templateName}");
        }
        
        _logger.LogInformation("Loading template from codebase: {Path}", codebaseTemplatePath);
        templateContent = await File.ReadAllTextAsync(codebaseTemplatePath);
        
        _templateCache[cacheKey] = templateContent;
        return templateContent;
    }
}
