using EGFlow.Layout.Services;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;

namespace EGFlow.Layout;

/// <summary>
/// NEW ARCHITECTURE: DocGenerator Worker
/// Listens to pdf-generation queue and generates PDFs
/// </summary>
public class DocGeneratorWorker : BackgroundService
{
    private readonly ILogger<DocGeneratorWorker> _logger;
    private readonly IQueueService _queueService;
    private readonly IDocGeneratorProcessor _processor;

    public DocGeneratorWorker(
        ILogger<DocGeneratorWorker> logger,
        IQueueService queueService,
        IDocGeneratorProcessor processor)
    {
        _logger = logger;
        _queueService = queueService;
        _processor = processor;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("DocGenerator Worker started - listening to {Queue}", QueueNames.PdfGenerationQueue);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Poll pdf-generation queue
                var message = await _queueService.ReceiveMessageAsync<PdfGenerationMessage>(
                    QueueNames.PdfGenerationQueue,
                    TimeSpan.FromMinutes(5));

                if (message != null)
                {
                    _logger.LogInformation("Received PDF generation request for item {ItemId} from batch {BatchId}",
                        message.ItemId, message.BatchId);

                    await _processor.ProcessPdfGenerationAsync(message, stoppingToken);
                    
                    _logger.LogInformation("Successfully generated PDF for item {ItemId}", message.ItemId);
                }
                else
                {
                    // No messages, wait before polling again
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in DocGenerator Worker");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
