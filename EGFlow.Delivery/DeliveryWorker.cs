using System.Text.Json;
using EGFlow.Delivery.Services;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;

namespace EGFlow.Delivery;

/// <summary>
/// NEW ARCHITECTURE: Delivery Worker
/// Handles delivery through various channels (email, SMS, digital mailbox, postal)
/// </summary>
public class DeliveryWorker : BackgroundService
{
    private readonly ILogger<DeliveryWorker> _logger;
    private readonly IQueueService _queueService;
    private readonly IBlobStorageService _blobService;
    private readonly IEmailDeliveryService _emailService;
    private readonly ISmsDeliveryService _smsService;
    private readonly IPostalBatchService _postalService;

    public DeliveryWorker(
        ILogger<DeliveryWorker> logger,
        IQueueService queueService,
        IBlobStorageService blobService,
        IEmailDeliveryService emailService,
        ISmsDeliveryService smsService,
        IPostalBatchService postalService)
    {
        _logger = logger;
        _queueService = queueService;
        _blobService = blobService;
        _emailService = emailService;
        _smsService = smsService;
        _postalService = postalService;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Delivery Worker started - listening to {Queue}", QueueNames.DeliveryQueue);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Poll delivery queue
                var message = await _queueService.ReceiveMessageAsync<DeliveryMessage>(
                    QueueNames.DeliveryQueue,
                    TimeSpan.FromMinutes(5));

                if (message != null)
                {
                    _logger.LogInformation("Processing delivery for item {ItemId} via {Channel}",
                        message.ItemId, message.PreferredDistribution);

                    await ProcessDeliveryAsync(message, stoppingToken);
                    
                    _logger.LogInformation("Successfully delivered item {ItemId}", message.ItemId);
                }
                else
                {
                    // No messages, wait before polling again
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

    private async Task ProcessDeliveryAsync(DeliveryMessage message, CancellationToken cancellationToken)
    {
        try
        {
            // Download PDF
            var documentsContainer = ContainerHelper.GetDocumentsContainer(message.OrgId, message.Year);
            var pdfPath = $"batch-items/{message.BatchId}/pdf/{message.ItemId}.pdf";
            
            var pdfExists = await _blobService.ExistsAsync(documentsContainer, pdfPath);
            
            if (!pdfExists)
            {
                throw new FileNotFoundException($"PDF not found: {documentsContainer}/{pdfPath}");
            }
            
            // Get PDF bytes and metadata
            var pdfBytes = await _blobService.DownloadAsBytesAsync(documentsContainer, pdfPath);
            
            // Load item JSON for additional metadata
            var jsonPath = $"batch-items/{message.BatchId}/jsons/{message.ItemId}.json";
            var jsonContent = await _blobService.DownloadAsStringAsync(documentsContainer, jsonPath);
            var invoiceItem = JsonSerializer.Deserialize<InvoiceItem>(jsonContent, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            
            if (invoiceItem == null)
            {
                throw new InvalidOperationException("Failed to deserialize invoice item");
            }
            
            // Deliver based on preferred distribution channel
            string trackingId;
            
            switch (message.PreferredDistribution?.ToLower())
            {
                case DistributionChannels.Email:
                    trackingId = await DeliverViaEmailAsync(message, invoiceItem, pdfBytes);
                    break;
                
                case DistributionChannels.SMS:
                    trackingId = await DeliverViaSmsAsync(message, invoiceItem, pdfBytes);
                    break;
                
                case DistributionChannels.DigitalMailbox:
                    trackingId = await DeliverToDigitalMailboxAsync(message, invoiceItem, pdfBytes);
                    break;
                
                case DistributionChannels.Postal:
                case DistributionChannels.Print:
                    trackingId = await DeliverViaPostalAsync(message, invoiceItem, pdfBytes);
                    break;
                
                default:
                    _logger.LogWarning("Unknown distribution channel: {Channel}, defaulting to email",
                        message.PreferredDistribution);
                    trackingId = await DeliverViaEmailAsync(message, invoiceItem, pdfBytes);
                    break;
            }
            
            _logger.LogInformation("Delivered item {ItemId} via {Channel} [Tracking: {TrackingId}]",
                message.ItemId, message.PreferredDistribution, trackingId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error delivering item {ItemId}", message.ItemId);
            
            // Handle retry logic
            message.AttemptCount++;
            message.LastAttemptAt = DateTime.UtcNow;
            message.LastError = ex.Message;
            
            if (message.AttemptCount >= QueueNames.MaxRetryAttempts)
            {
                _logger.LogError("Max retries exceeded for item {ItemId}, moving to poison queue", message.ItemId);
                await _queueService.SendMessageAsync(QueueNames.DeliveryPoisonQueue, message);
            }
            else
            {
                var retryDelay = QueueNames.RetryDelays[message.AttemptCount - 1];
                _logger.LogWarning("Retry {Attempt}/{Max} for item {ItemId} after {Delay}",
                    message.AttemptCount, QueueNames.MaxRetryAttempts, message.ItemId, retryDelay);
                
                await Task.Delay(retryDelay, cancellationToken);
                await _queueService.SendMessageAsync(QueueNames.DeliveryQueue, message);
            }
            
            throw;
        }
    }

    private async Task<string> DeliverViaEmailAsync(DeliveryMessage message, InvoiceItem item, byte[] pdfBytes)
    {
        _logger.LogInformation("Delivering via email to {Email}", message.RecipientEmail);
        
        if (string.IsNullOrWhiteSpace(message.RecipientEmail))
        {
            throw new InvalidOperationException("Recipient email is required for email delivery");
        }
        
        var trackingId = await _emailService.SendEmailAsync(
            toEmail: message.RecipientEmail,
            toName: item.RecipientName ?? message.RecipientEmail,
            subject: $"Invoice {item.InvoiceNumber}",
            pdfUrl: $"https://storage.egflow.com/{message.PdfBlobPath}",
            pdfAttachment: pdfBytes);
        
        return trackingId;
    }

    private async Task<string> DeliverViaSmsAsync(DeliveryMessage message, InvoiceItem item, byte[] pdfBytes)
    {
        _logger.LogInformation("Delivering via SMS to {Phone}", message.RecipientPhone);
        
        if (string.IsNullOrWhiteSpace(message.RecipientPhone))
        {
            throw new InvalidOperationException("Recipient phone is required for SMS delivery");
        }
        
        var trackingId = await _smsService.SendSmsAsync(
            toPhone: message.RecipientPhone,
            customerName: item.RecipientName ?? "Customer",
            invoiceNumber: item.InvoiceNumber ?? message.ItemId,
            pdfUrl: $"https://storage.egflow.com/{message.PdfBlobPath}");
        
        return trackingId;
    }

    private async Task<string> DeliverToDigitalMailboxAsync(DeliveryMessage message, InvoiceItem item, byte[] pdfBytes)
    {
        _logger.LogInformation("Delivering to digital mailbox for recipient {Name}", item.RecipientName);
        
        // Implement digital mailbox integration here
        // For now, mock implementation
        await Task.Delay(100); // Simulate API call
        
        var trackingId = $"DM-{Guid.NewGuid().ToString("N")[..12].ToUpper()}";
        _logger.LogInformation("Digital mailbox delivery simulated [Tracking: {TrackingId}]", trackingId);
        
        return trackingId;
    }

    private async Task<string> DeliverViaPostalAsync(DeliveryMessage message, InvoiceItem item, byte[] pdfBytes)
    {
        _logger.LogInformation("Queueing for postal delivery - Invoice: {InvoiceNumber}", item.InvoiceNumber);
        
        // Add to postal batch
        var scheduledDate = DateTime.UtcNow.AddDays(1); // Next day delivery
        var schedule = PostalSchedule.NextDay;
        
        var postalBatch = await _postalService.CreateOrGetBatchAsync(
            message.OrgId,
            scheduledDate,
            schedule);

        var postalItem = new PostalBatchItem
        {
            ItemId = message.ItemId,
            BatchId = message.BatchId,
            DocumentRef = item.InvoiceNumber ?? message.ItemId,
            CustomerId = message.OrgId,
            CustomerName = item.RecipientName ?? "",
            PdfPath = message.PdfBlobPath,
            PageCount = 4, // Could extract from PDF metadata
            PostalCode = "", // Could extract from item.Data
            City = ""
        };

        await _postalService.AddItemToBatchAsync(
            message.OrgId,
            postalBatch.PostalBatchId,
            postalItem);

        var trackingId = $"POST-{Guid.NewGuid().ToString("N")[..12].ToUpper()}";
        _logger.LogInformation("Added to postal batch {PostalBatchId} [Tracking: {TrackingId}]",
            postalBatch.PostalBatchId, trackingId);
        
        return trackingId;
    }
}
