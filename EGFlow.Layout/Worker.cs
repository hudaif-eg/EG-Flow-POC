using EGFlow.Layout.Services;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;
using Newtonsoft.Json;

namespace EGFlow.Layout;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly IQueueService _queueService;
    private readonly IBlobStorageService _blobService;
    private readonly ITemplateEngine _templateEngine;
    private readonly IPdfGeneratorService _pdfGenerator;
    private readonly IItemMetadataService _itemMetadataService;
    private readonly Dictionary<string, string> _templateCache = new();   

    public Worker(
        ILogger<Worker> logger,
        IQueueService queueService,
        IBlobStorageService blobService,
        ITemplateEngine templateEngine,
        IPdfGeneratorService pdfGenerator,
        IItemMetadataService itemMetadataService)
    {
        _logger = logger;
        _queueService = queueService;
        _blobService = blobService;
        _templateEngine = templateEngine;
        _pdfGenerator = pdfGenerator;
        _itemMetadataService = itemMetadataService;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Layout Worker started at: {time}", DateTimeOffset.Now);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Poll layout queue
                var message = await _queueService.ReceiveMessageAsync<LayoutQueueMessage>(
                    QueueNames.LayoutQueue);

                if (message != null)
                {
                    _logger.LogInformation("Generating PDF for invoice {Index} in batch {BatchId}",
                        message.InvoiceIndex, message.BatchId);

                    await ProcessInvoiceAsync(message, stoppingToken);
                }
                else
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in Layout Worker");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task<string> LoadTemplateAsync(string customerId, string? templateId)
    {
        try
        {
            // Build cache key
            var cacheKey = string.IsNullOrEmpty(templateId) 
                ? $"customer:{customerId}" 
                : $"template:{templateId}";

            // Return from cache if already loaded
            if (_templateCache.TryGetValue(cacheKey, out var cachedTemplate))
            {
                _logger.LogInformation("Using cached template: {CacheKey}", cacheKey);
                return cachedTemplate;
            }

            string templateContent;

            // Try to load from organization metadata first
            if (!string.IsNullOrEmpty(customerId))
            {
                try
                {
                    var container = ContainerHelper.GetDataContainer(customerId);
                    var orgJson = await _blobService.DownloadAsStringAsync(container, "organization.json");
                    
                    if (!string.IsNullOrEmpty(orgJson))
                    {
                        var org = JsonConvert.DeserializeObject<OrganizationMetadata>(orgJson);
                        
                        // Check if organization has custom invoice template
                        if (org?.Templates?.Invoice != null)
                        {
                            var orgTemplatePath = org.Templates.Invoice;
                            
                            // Check if it's a blob path (contains "-data/")
                            if (orgTemplatePath.Contains("-data/"))
                            {
                                // Extract container and path
                                var parts = orgTemplatePath.Split(new[] { '/' }, 2);
                                var blobContainer = parts[0];
                                var blobPath = parts[1];
                                
                                _logger.LogInformation("Loading custom template from blob: {Path}", orgTemplatePath);
                                templateContent = await _blobService.DownloadAsStringAsync(blobContainer, blobPath);
                                
                                if (!string.IsNullOrEmpty(templateContent))
                                {
                                    _templateCache[cacheKey] = templateContent;
                                    _logger.LogInformation("Loaded custom template from blob ({Size} chars)", templateContent.Length);
                                    return templateContent;
                                }
                            }
                            else
                            {
                                // Standard template path from codebase
                                _logger.LogInformation("Loading standard template: {Path}", orgTemplatePath);
                                var filePath = Path.Combine(AppContext.BaseDirectory, orgTemplatePath);
                                
                                if (File.Exists(filePath))
                                {
                                    templateContent = await File.ReadAllTextAsync(filePath);
                                    _templateCache[cacheKey] = templateContent;
                                    _logger.LogInformation("Loaded standard template ({Size} chars)", templateContent.Length);
                                    return templateContent;
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not load organization metadata, falling back to default template");
                }
            }

            // Fallback: Load from codebase Templates folder
            string templateFileName;
            
            if (!string.IsNullOrEmpty(templateId))
            {
                // Use specific template ID
                templateFileName = $"invoice-{templateId}.hbs";
            }
            else
            {
                // Try customer-specific template first
                var customerTemplate = $"invoice-{customerId}.hbs";
                var customerTemplatePath = Path.Combine(AppContext.BaseDirectory, "Templates", customerTemplate);
                
                if (File.Exists(customerTemplatePath))
                {
                    templateFileName = customerTemplate;
                    _logger.LogInformation("Found customer-specific template: {Template}", customerTemplate);
                }
                else
                {
                    // Fall back to standard template
                    templateFileName = "invoice-standard.hbs";
                    _logger.LogInformation("Using standard template for customer {CustomerId}", customerId);
                }
            }

            var templatePath = Path.Combine(AppContext.BaseDirectory, "Templates", templateFileName);

            if (!File.Exists(templatePath))
            {
                _logger.LogError("Template file not found at {Path}", templatePath);
                throw new FileNotFoundException($"Template not found: {templatePath}");
            }

            templateContent = await File.ReadAllTextAsync(templatePath);
            
            // Cache the template
            _templateCache[cacheKey] = templateContent;
            
            _logger.LogInformation("Loaded template: {Template} ({Size} chars)", 
                templateFileName, templateContent.Length);

            return templateContent;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading template");
            throw;
        }
    }

    private async Task ProcessInvoiceAsync(LayoutQueueMessage message, CancellationToken cancellationToken)
    {
        string? itemId = null;
        
        try
        {
            // Download from {customerId}-documents-{year}/batch-items/{batchId}/jsons/{invoiceNumber}.json
            var documentsContainer = ContainerHelper.GetDocumentsContainer(message.CustomerId, message.Year);
            
            // 1. Download invoice JSON
            var json = await _blobService.DownloadAsStringAsync(
                documentsContainer,
                message.InvoiceJsonPath);

            var invoice = JsonConvert.DeserializeObject<StandardInvoice>(json);

            if (invoice == null)
            {
                _logger.LogError("Failed to deserialize invoice JSON");
                return;
            }

            // Generate item ID
            itemId = $"{message.BatchId}-{message.CustomerId}-{invoice.InvoiceNumber}";
            
            // Update item status to Processing
            await _itemMetadataService.UpdateStatusAsync(
                message.CustomerId,
                message.Year,
                message.BatchId,
                itemId,
                ItemStatus.Processing);

            // 2. Load appropriate template (customer-specific or override)
            var templateContent = await LoadTemplateAsync(message.CustomerId, message.TemplateId);

            // 3. Render HTML from template
            var html = await _templateEngine.RenderAsync(templateContent, invoice);

            _logger.LogInformation("Rendered HTML for invoice {InvoiceNumber} ({Length} characters)",
                invoice.InvoiceNumber, html.Length);

            // Save HTML to batch-items/{batchId}/html/{invoiceNumber}.html
            var htmlPath = ContainerHelper.Paths.InvoiceHtml(message.BatchId, invoice.InvoiceNumber);
            await _blobService.UploadAsync(
                documentsContainer,
                htmlPath,
                html);

            _logger.LogInformation("Saved HTML to {Container}/{Path}", documentsContainer, htmlPath);
            
            // Update item with HTML path
            await _itemMetadataService.UpdateHtmlPathAsync(
                message.CustomerId,
                message.Year,
                message.BatchId,
                itemId,
                htmlPath);

            // 5. Generate PDF from HTML
            var pdfBytes = await _pdfGenerator.GeneratePdfAsync(html);

            // Save PDF to batch-items/{batchId}/pdf/{invoiceNumber}.pdf
            var pdfPath = ContainerHelper.Paths.InvoicePdf(message.BatchId, invoice.InvoiceNumber);
            await _blobService.UploadAsync(
                documentsContainer,
                pdfPath,
                pdfBytes);

            _logger.LogInformation("Generated and saved PDF to {Container}/{Path} ({Size} bytes)",
                documentsContainer, pdfPath, pdfBytes.Length);

            // Update item with PDF path and status to Ready
            await _itemMetadataService.UpdatePdfPathAsync(
                message.CustomerId,
                message.Year,
                message.BatchId,
                itemId,
                pdfPath);
                
            await _itemMetadataService.UpdateStatusAsync(
                message.CustomerId,
                message.Year,
                message.BatchId,
                itemId,
                ItemStatus.Ready);

            // 7. Queue for delivery
            await _queueService.SendMessageAsync(QueueNames.DeliveryQueue, new DeliveryQueueMessage
            {
                BatchId = message.BatchId,
                InvoicePdfPath = pdfPath,
                InvoiceIndex = message.InvoiceIndex,
                InvoiceNumber = invoice.InvoiceNumber,
                CustomerEmail = invoice.Customer.Email,
                CustomerPhone = invoice.Customer.Phone,
                CustomerId = message.CustomerId,
                Year = message.Year,
                CustomerName = $"{invoice.Customer.FirstName} {invoice.Customer.LastName}",
                PostalCode = invoice.Address.PostalCode,
                City = invoice.Address.City
            });
            
            _logger.LogInformation("Invoice {InvoiceNumber} ready for delivery", invoice.InvoiceNumber);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing invoice layout");
            
            if (itemId != null)
            {
                await _itemMetadataService.UpdateStatusAsync(
                    message.CustomerId,
                    message.Year,
                    message.BatchId,
                    itemId,
                    ItemStatus.Failed,
                    ex.Message);
            }
        }
    }
}