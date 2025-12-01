using EGFlow.Mapper.Services;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;

namespace EGFlow.Mapper;

/// <summary>
/// NEW ARCHITECTURE: BatchFiles Worker
/// Listens to batch-files queue and processes XML batches
/// </summary>
public class BatchFilesWorker : BackgroundService
{
    private readonly ILogger<BatchFilesWorker> _logger;
    private readonly IQueueService _queueService;
    private readonly IBatchFilesProcessor _processor;

    public BatchFilesWorker(
        ILogger<BatchFilesWorker> logger,
        IQueueService _queueService,
        IBatchFilesProcessor processor)
    {
        _logger = logger;
        this._queueService = _queueService;
        _processor = processor;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BatchFiles Worker started - listening to {Queue}", QueueNames.BatchFilesQueue);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Poll batch-files queue
                var message = await _queueService.ReceiveMessageAsync<BatchFileMessage>(
                    QueueNames.BatchFilesQueue,
                    TimeSpan.FromMinutes(5));

                if (message != null)
                {
                    _logger.LogInformation("Received batch file message: {BatchId} for org {OrgId}",
                        message.BatchId, message.OrgId);

                    await _processor.ProcessBatchFileAsync(message, stoppingToken);
                    
                    _logger.LogInformation("Successfully processed batch {BatchId}", message.BatchId);
                }
                else
                {
                    // No messages, wait before polling again
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in BatchFiles Worker");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
