using EGFlow.Parser.Services;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;

namespace EGFlow.Parser;

/// <summary>
/// NEW ARCHITECTURE: BatchFileItem Worker
/// Listens to batch-file-items queue and processes individual items
/// </summary>
public class BatchFileItemWorker : BackgroundService
{
    private readonly ILogger<BatchFileItemWorker> _logger;
    private readonly IQueueService _queueService;
    private readonly IBatchFileItemProcessor _processor;

    public BatchFileItemWorker(
        ILogger<BatchFileItemWorker> logger,
        IQueueService queueService,
        IBatchFileItemProcessor processor)
    {
        _logger = logger;
        _queueService = queueService;
        _processor = processor;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BatchFileItem Worker started - listening to {Queue}", QueueNames.BatchFileItemsQueue);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Poll batch-file-items queue
                var message = await _queueService.ReceiveMessageAsync<BatchFileItemMessage>(
                    QueueNames.BatchFileItemsQueue,
                    TimeSpan.FromMinutes(5));

                if (message != null)
                {
                    _logger.LogInformation("Received batch file item message: {ItemId} from batch {BatchId}",
                        message.ItemId, message.BatchId);

                    await _processor.ProcessItemAsync(message, stoppingToken);
                    
                    _logger.LogInformation("Successfully processed item {ItemId}", message.ItemId);
                }
                else
                {
                    // No messages, wait before polling again
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in BatchFileItem Worker");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
