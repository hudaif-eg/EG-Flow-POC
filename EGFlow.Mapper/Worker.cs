using EGFlow.Mapper.Services;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;

namespace EGFlow.Mapper;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly IQueueService _queueService;
    private readonly IBlobStorageService _blobService;
    private readonly IMappingConfigLoader _configLoader;
    private readonly IXmlTransformService _transformService;
    private readonly IBatchMetadataService _metadataService;

    public Worker(
        ILogger<Worker> logger,
        IQueueService queueService,
        IBlobStorageService blobService,
        IMappingConfigLoader configLoader,
        IXmlTransformService transformService,
        IBatchMetadataService metadataService)
    {
        _logger = logger;
        _queueService = queueService;
        _blobService = blobService;
        _configLoader = configLoader;
        _transformService = transformService;
        _metadataService = metadataService;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Mapper Worker started - polling mapper-queue");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Poll mapper queue for messages
                var message = await _queueService.ReceiveMessageAsync<MapperQueueMessage>(
                    QueueNames.MapperQueue,
                    TimeSpan.FromMinutes(5));

                if (message != null)
                {
                    _logger.LogInformation("Received message - Processing batch {BatchId} for customer {CustomerId}",
                        message.BatchId, message.CustomerId);

                    await ProcessBatchAsync(message, stoppingToken);
                }
                else
                {
                    // No messages, wait before polling again
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in Mapper Worker");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ProcessBatchAsync(MapperQueueMessage message, CancellationToken cancellationToken)
    {
        try
        {
            //Update status: Transforming
            await _metadataService.UpdateStatusAsync(message.CustomerId, message.Year, message.BatchId, BatchStatus.Transforming);
            
            _logger.LogInformation("Step 1: Loading mapping configuration for {CustomerId}", message.CustomerId);

            // 1. Load mapping configuration
            var config = await _configLoader.LoadConfigAsync(message.CustomerId);
            if (config == null)
            {
                _logger.LogError("No mapping config found for {CustomerId}", message.CustomerId);
                return;
            }

            _logger.LogInformation("Mapping config loaded for {CustomerId}", message.CustomerId);
            _logger.LogInformation("Step 2: Downloading original XML from {Path}", message.OriginalXmlPath);

            // download from {customerId}-batches-{year}/incoming/{batchId}-original.xml
            var batchesContainer = ContainerHelper.GetBatchesContainer(message.CustomerId, message.Year);
            var originalXml = await _blobService.DownloadAsStringAsync(
                batchesContainer,
                message.OriginalXmlPath);

            // just for test: Force failure if filename contains "FORCE-FAIL" (for testing only)
            if (message.OriginalXmlPath.Contains("FORCE-FAIL", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("TEST MODE: Forcing failure for file: {Path}", message.OriginalXmlPath);
                throw new Exception("TEST FAILURE: Simulating mapper error (filename contains FORCE-FAIL)");
            }

            _logger.LogInformation("Downloaded original XML ({Length} characters)", originalXml.Length);
            _logger.LogInformation("Step 3: Transforming to standard XML");

            // 3. Transform to standard XML
            var standardXml = await _transformService.TransformToStandardXmlAsync(originalXml, config);

            _logger.LogInformation("Transformation complete ({Length} characters)", standardXml.Length);
            _logger.LogInformation("Step 4: Uploading standard XML");

            // Upload to {customerId}-batches-{year}/processing/{batchId}-standard.xml
            var standardXmlPath = ContainerHelper.Paths.StandardXml(message.BatchId);
            await _blobService.UploadAsync(
                batchesContainer,
                standardXmlPath,
                standardXml);

            _logger.LogInformation("Standard XML uploaded to {Container}/{Path}", batchesContainer, standardXmlPath);
            
            //Update metadata with transformation info
            await _metadataService.UpdateTransformationInfoAsync(
                message.CustomerId,
                message.Year,
                message.BatchId,
                standardXmlPath,
                batchesContainer);
            
            _logger.LogInformation("Step 5: Queueing for parser");

            // 5. Queue for parsing
            await _queueService.SendMessageAsync(QueueNames.ParserQueue, new ParserQueueMessage
            {
                BatchId = message.BatchId,
                StandardXmlPath = standardXmlPath,
                CustomerId = message.CustomerId,  // Pass through for template selection
                Year = message.Year
            });

            _logger.LogInformation("Mapped batch {BatchId} successfully - queued for parsing", message.BatchId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing batch {BatchId}", message.BatchId);
            
            // Move to failed folder
            await _metadataService.MoveToFailedAsync(
                message.CustomerId,
                message.Year,
                message.BatchId, 
                ex.Message);
        }
    }
}