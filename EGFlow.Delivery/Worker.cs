using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;
using EGFlow.Delivery.Services;

namespace EGFlow.Delivery;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly IQueueService _queueService;
    private readonly IBlobStorageService _blobService;
    private readonly IItemMetadataService _itemMetadataService;
    private readonly IBatchMetadataService _batchMetadataService;
    private readonly IPostalBatchService _postalBatchService;
    private readonly IEmailDeliveryService _emailDeliveryService;
    private readonly ISmsDeliveryService _smsDeliveryService;

    public Worker(
        ILogger<Worker> logger,
        IQueueService queueService,
        IBlobStorageService blobService,
        IItemMetadataService itemMetadataService,
        IBatchMetadataService batchMetadataService,
        IPostalBatchService postalBatchService,
        IEmailDeliveryService emailDeliveryService,
        ISmsDeliveryService smsDeliveryService)
    {
        _logger = logger;
        _queueService = queueService;
        _blobService = blobService;
        _itemMetadataService = itemMetadataService;
        _batchMetadataService = batchMetadataService;
        _postalBatchService = postalBatchService;
        _emailDeliveryService = emailDeliveryService;
        _smsDeliveryService = smsDeliveryService;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Delivery Worker started at: {time}", DateTimeOffset.Now);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Poll delivery queue
                var message = await _queueService.ReceiveMessageAsync<DeliveryQueueMessage>(
                    QueueNames.DeliveryQueue);

                if (message != null)
                {
                    _logger.LogInformation("Processing delivery for invoice {InvoiceNumber}",
                        message.InvoiceNumber);

                    await ProcessDeliveryAsync(message, stoppingToken);
                }
                else
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in Delivery Worker");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ProcessDeliveryAsync(DeliveryQueueMessage message, CancellationToken cancellationToken)
    {
        string? itemId = null;
        
        try
        {
            // Generate item ID from message
            itemId = $"{message.BatchId}-{message.CustomerId}-{message.InvoiceNumber}";
            
            // Update item status to processing
            await _itemMetadataService.UpdateStatusAsync(
                message.CustomerId,
                message.Year,
                message.BatchId, 
                itemId, 
                ItemStatus.Processing);

            // ⭐ NEW: Download PDF from {customerId}-documents-{year}/batch-items/{batchId}/pdf/
            var documentsContainer = ContainerHelper.GetDocumentsContainer(message.CustomerId, message.Year);
            
            var pdfExists = await _blobService.ExistsAsync(
                documentsContainer,
                message.InvoicePdfPath);

            if (!pdfExists)
            {
                _logger.LogError("PDF not found in {Container}/{Path}", 
                    documentsContainer, message.InvoicePdfPath);
                    
                await _itemMetadataService.UpdateStatusAsync(
                    message.CustomerId,
                    message.Year,
                    message.BatchId, 
                    itemId, 
                    ItemStatus.Failed,
                    "PDF file not found");
                return;
            }

            _logger.LogInformation("✅ PDF found in {Container}/{Path}",
                documentsContainer, message.InvoicePdfPath);

            // Determine delivery channel
            var channel = DetermineChannel(message);
            var deliveryMethod = channel switch
            {
                "Email" => DeliveryMethod.Email,
                "SMS" => DeliveryMethod.Email, // SMS includes email fallback
                "Postal" => DeliveryMethod.Postal,
                _ => DeliveryMethod.Email
            };

            // Update delivery method
            await _itemMetadataService.UpdateDeliveryInfoAsync(
                message.CustomerId,
                message.Year,
                message.BatchId,
                itemId,
                deliveryMethod);

            // Mock delivery
            var trackingId = await DeliverAsync(channel, message, itemId);

            // Mark as delivered
            await _itemMetadataService.UpdateStatusAsync(
                message.CustomerId,
                message.Year,
                message.BatchId, 
                itemId, 
                ItemStatus.Delivered);

            await _itemMetadataService.UpdateDeliveryInfoAsync(
                message.CustomerId,
                message.Year,
                message.BatchId,
                itemId,
                deliveryMethod,
                trackingId);

            // Update batch processed count
            await _batchMetadataService.UpdateProcessedCountAsync(
                message.CustomerId,
                message.Year,
                message.BatchId,
                1); // Increment by 1

            _logger.LogInformation("✅ Delivered invoice {InvoiceNumber} via {Channel} [Tracking: {TrackingId}]",
                message.InvoiceNumber, channel, trackingId);

            // Check if batch is complete
            await CheckBatchCompletionAsync(message.CustomerId, message.Year, message.BatchId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error delivering invoice {InvoiceNumber}", message.InvoiceNumber);
            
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

    private async Task CheckBatchCompletionAsync(string orgId, int year, string batchId)
    {
        try
        {
            var batch = await _batchMetadataService.GetAsync(orgId, year, batchId);
            if (batch == null) return;

            // Get all items in batch
            var items = await _itemMetadataService.GetBatchItemsAsync(orgId, year, batchId);
            
            var deliveredCount = items.Count(i => i.Status == ItemStatus.Delivered);
            var failedCount = items.Count(i => i.Status == ItemStatus.Failed);
            var totalProcessed = deliveredCount + failedCount;

            _logger.LogInformation("Batch {BatchId} progress: {Delivered} delivered, {Failed} failed, {Total} total items",
                batchId, deliveredCount, failedCount, items.Count);

            // If all items processed, move batch to completed or failed
            if (totalProcessed >= items.Count && items.Count > 0)
            {
                if (failedCount == items.Count)
                {
                    // All failed
                    await _batchMetadataService.MoveToFailedAsync(orgId, year, batchId, $"All {failedCount} items failed");
                    _logger.LogError("❌ Batch {BatchId} moved to failed - all items failed", batchId);
                }
                else
                {
                    // At least some succeeded
                    await _batchMetadataService.MoveToCompletedAsync(orgId, year, batchId);
                    _logger.LogInformation("✅ Batch {BatchId} completed: {Delivered}/{Total} delivered, {Failed} failed",
                        batchId, deliveredCount, items.Count, failedCount);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking batch completion for {BatchId}", batchId);
        }
    }

    private string DetermineChannel(DeliveryQueueMessage message)
    {
        if (!string.IsNullOrEmpty(message.CustomerEmail))
            return "Email";

        if (!string.IsNullOrEmpty(message.CustomerPhone))
            return "SMS";

        return "Postal";
    }

    private async Task<string> DeliverAsync(string channel, DeliveryQueueMessage message, string itemId)
    {
        switch (channel)
        {
            case "Email":
                // Download PDF bytes for attachment
                var documentsContainer = ContainerHelper.GetDocumentsContainer(message.CustomerId, message.Year);
                var pdfBytes = await _blobService.DownloadAsBytesAsync(documentsContainer, message.InvoicePdfPath);
                
                // Send via real or mock email service
                var emailTrackingId = await _emailDeliveryService.SendEmailAsync(
                    toEmail: message.CustomerEmail ?? "",
                    toName: message.CustomerName ?? "",
                    subject: $"Invoice {message.InvoiceNumber}",
                    pdfUrl: $"https://storage.egflow.com/{documentsContainer}/{message.InvoicePdfPath}",
                    pdfAttachment: pdfBytes);
                
                return emailTrackingId;

            case "SMS":
                // Send via real or mock SMS service
                var smsTrackingId = await _smsDeliveryService.SendSmsAsync(
                    toPhone: message.CustomerPhone ?? "",
                    customerName: message.CustomerName ?? "",
                    invoiceNumber: message.InvoiceNumber,
                    pdfUrl: $"https://storage.egflow.com/{message.CustomerId}-documents-{message.Year}/{message.InvoicePdfPath}");
                
                return smsTrackingId;

            case "Postal":
                _logger.LogInformation("📮 Queuing for postal delivery - Invoice: {InvoiceNumber}",
                    message.InvoiceNumber);
                
                // Add to postal batch
                var scheduledDate = DateTime.UtcNow.AddDays(1); // Next day delivery
                var schedule = PostalSchedule.NextDay;
                var postalBatch = await _postalBatchService.CreateOrGetBatchAsync(
                    message.CustomerId, 
                    scheduledDate, 
                    schedule);

                var postalItem = new PostalBatchItem
                {
                    ItemId = itemId ?? string.Empty,
                    BatchId = message.BatchId,
                    DocumentRef = message.InvoiceNumber,
                    CustomerId = message.CustomerId,
                    CustomerName = message.CustomerName ?? "",
                    PdfPath = message.InvoicePdfPath,
                    PageCount = 4, // Assume 4 pages (could be extracted from PDF metadata)
                    PostalCode = message.PostalCode ?? "",
                    City = message.City ?? ""
                };

                await _postalBatchService.AddItemToBatchAsync(
                    message.CustomerId, 
                    postalBatch.PostalBatchId, 
                    postalItem);

                var trackingId = Guid.NewGuid().ToString("N")[..12].ToUpper();
                _logger.LogInformation("✅ Added to postal batch {PostalBatchId} [Tracking: POST-{TrackingId}]", 
                    postalBatch.PostalBatchId, trackingId);
                return $"POST-{trackingId}";

                
            default:
                return Guid.NewGuid().ToString("N")[..12].ToUpper();
        }
    }
}