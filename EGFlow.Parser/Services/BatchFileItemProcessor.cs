using System.Text.Json;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;

namespace EGFlow.Parser.Services;

/// <summary>
/// NEW ARCHITECTURE: Processes individual batch file items
/// Reads JSON from blob, validates, queues for PDF generation
/// </summary>
public interface IBatchFileItemProcessor
{
    Task ProcessItemAsync(BatchFileItemMessage message, CancellationToken cancellationToken);
}

public class BatchFileItemProcessor : IBatchFileItemProcessor
{
    private readonly ILogger<BatchFileItemProcessor> _logger;
    private readonly IBlobStorageService _blobService;
    private readonly IQueueService _queueService;
    
    public BatchFileItemProcessor(
        ILogger<BatchFileItemProcessor> logger,
        IBlobStorageService blobService,
        IQueueService queueService)
    {
        _logger = logger;
        _blobService = blobService;
        _queueService = queueService;
    }
    
    public async Task ProcessItemAsync(BatchFileItemMessage message, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing batch file item {ItemId} from batch {BatchId}", 
            message.ItemId, message.BatchId);
        
        try
        {
            // 1. Download JSON from blob
            _logger.LogInformation("Downloading item JSON from blob");
            var documentsContainer = ContainerHelper.GetDocumentsContainer(message.OrgId, message.Year);
            var jsonPath = $"batch-items/{message.BatchId}/jsons/{message.ItemId}.json";
            
            var jsonContent = await _blobService.DownloadAsStringAsync(documentsContainer, jsonPath);
            
            // 2. Deserialize and validate
            var invoiceItem = JsonSerializer.Deserialize<InvoiceItem>(jsonContent, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            
            if (invoiceItem == null)
            {
                throw new InvalidOperationException($"Failed to deserialize invoice item {message.ItemId}");
            }
            
            // 3. Validate required fields
            ValidateInvoiceItem(invoiceItem);
            
            _logger.LogInformation("Item validated: {InvoiceNumber}, template: {Template}, distribution: {Distribution}",
                invoiceItem.InvoiceNumber, invoiceItem.Template, invoiceItem.PreferredDistribution);
            
            // 4. Queue for PDF generation (ALL items go through PDF generation first)
            await _queueService.SendMessageAsync(QueueNames.PdfGenerationQueue, new PdfGenerationMessage
            {
                BatchId = message.BatchId,
                ItemId = message.ItemId,
                OrgId = message.OrgId,
                JsonBlobPath = $"{documentsContainer}/{jsonPath}",
                TemplateName = invoiceItem.Template,
                Year = message.Year
            });
            
            _logger.LogInformation("Item {ItemId} queued for PDF generation", message.ItemId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing batch file item {ItemId}", message.ItemId);
            
            // Check retry count
            message.AttemptCount++;
            message.LastAttemptAt = DateTime.UtcNow;
            message.LastError = ex.Message;
            
            if (message.AttemptCount >= QueueNames.MaxRetryAttempts)
            {
                _logger.LogError("Max retries exceeded for item {ItemId}, moving to poison queue", message.ItemId);
                await _queueService.SendMessageAsync(QueueNames.BatchFileItemsPoisonQueue, message);
            }
            else
            {
                var retryDelay = QueueNames.RetryDelays[message.AttemptCount - 1];
                _logger.LogWarning("Retry {Attempt}/{Max} for item {ItemId} after {Delay}", 
                    message.AttemptCount, QueueNames.MaxRetryAttempts, message.ItemId, retryDelay);
                
                await Task.Delay(retryDelay, cancellationToken);
                await _queueService.SendMessageAsync(QueueNames.BatchFileItemsQueue, message);
            }
            
            throw;
        }
    }
    
    private void ValidateInvoiceItem(InvoiceItem item)
    {
        var errors = new List<string>();
        
        if (string.IsNullOrWhiteSpace(item.OrgId))
            errors.Add("org-id is required");
        
        if (string.IsNullOrWhiteSpace(item.Template))
            errors.Add("template is required");
        
        if (string.IsNullOrWhiteSpace(item.PreferredDistribution))
            errors.Add("preferred-distribution is required");
        
        // Validate distribution channel
        var validChannels = new[] { 
            DistributionChannels.Email, 
            DistributionChannels.SMS, 
            DistributionChannels.DigitalMailbox, 
            DistributionChannels.Postal, 
            DistributionChannels.Print 
        };
        
        if (!validChannels.Contains(item.PreferredDistribution?.ToLower()))
        {
            errors.Add($"preferred-distribution must be one of: {string.Join(", ", validChannels)}");
        }
        
        // Validate recipient info based on distribution channel
        switch (item.PreferredDistribution?.ToLower())
        {
            case DistributionChannels.Email:
                if (string.IsNullOrWhiteSpace(item.RecipientEmail))
                    errors.Add("recipient-email is required for email distribution");
                break;
            
            case DistributionChannels.SMS:
                if (string.IsNullOrWhiteSpace(item.RecipientPhone))
                    errors.Add("recipient-phone is required for SMS distribution");
                break;
        }
        
        if (errors.Any())
        {
            throw new ValidationException($"Invoice item validation failed: {string.Join(", ", errors)}");
        }
    }
}

public class ValidationException : Exception
{
    public ValidationException(string message) : base(message) { }
}
