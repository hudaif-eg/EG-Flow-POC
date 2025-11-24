using EGFlow.Parser.Services;
using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using EGFlow.Shared.Services;
using Newtonsoft.Json;
using System.Diagnostics;
using System.Runtime.Intrinsics.X86;

namespace EGFlow.Parser;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly IQueueService _queueService;
    private readonly IBlobStorageService _blobService;
    private readonly IXmlParserService _parserService;
    private readonly IBatchMetadataService _metadataService;
    private readonly IItemMetadataService _itemMetadataService;

    public Worker(
        ILogger<Worker> logger,
        IQueueService queueService,
        IBlobStorageService blobService,
        IXmlParserService parserService,
        IBatchMetadataService metadataService,
        IItemMetadataService itemMetadataService)
    {
        _logger = logger;
        _queueService = queueService;
        _blobService = blobService;
        _parserService = parserService;
        _metadataService = metadataService;
        _itemMetadataService = itemMetadataService;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Parser Worker started - polling parser-queue");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Poll parser queue
                var message = await _queueService.ReceiveMessageAsync<ParserQueueMessage>(
                    QueueNames.ParserQueue);

                if (message != null)
                {
                    _logger.LogInformation("Parsing batch {BatchId}", message.BatchId);
                    await ProcessBatchAsync(message, stoppingToken);
                }
                else
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in Parser Worker");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ProcessBatchAsync(ParserQueueMessage message, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Downloading standard XML");

            // ⭐ NEW: Download from {customerId}-batches-{year}/processing/{batchId}-standard.xml
            var batchesContainer = ContainerHelper.GetBatchesContainer(message.CustomerId, message.Year);
            var standardXml = await _blobService.DownloadAsStringAsync(
                batchesContainer,
                message.StandardXmlPath);

            _logger.LogInformation("Parsing XML to invoice list");

            // 2. Parse to invoice list
            var invoices = await _parserService.ParseStandardXmlAsync(standardXml);

            _logger.LogInformation("Parsed {Count} invoices from batch {BatchId}",
                invoices.Count, message.BatchId);

            //  Update metadata: Parsing status and invoice count
            await _metadataService.UpdateStatusAsync(message.CustomerId, message.Year, message.BatchId, BatchStatus.Parsing);
            await _metadataService.UpdateInvoiceCountAsync(message.CustomerId, message.Year, message.BatchId, invoices.Count);

            // Save to {customerId}-documents-{year}/batch-items/{batchId}/
            var documentsContainer = ContainerHelper.GetDocumentsContainer(message.CustomerId, message.Year);

            // 3. Save each invoice as JSON and queue for layout
            for (int i = 0; i < invoices.Count; i++)
            {
                var invoice = invoices[i];
                var json = JsonConvert.SerializeObject(invoice, Formatting.Indented);

                _logger.LogInformation("Saving invoice {Index}/{Total} as JSON", i + 1, invoices.Count);

                // Save to batch-items/{batchId}/jsons/{invoiceNumber}.json
                var jsonPath = ContainerHelper.Paths.InvoiceJson(message.BatchId, invoice.InvoiceNumber);
                await _blobService.UploadAsync(
                    documentsContainer,
                    jsonPath,
                    json);

                _logger.LogInformation("Saved to {Container}/{Path}", documentsContainer, jsonPath);

                // CREATE ITEM METADATA
                var itemId = $"{message.BatchId}-{message.CustomerId}-{invoice.InvoiceNumber}";
                await _itemMetadataService.CreateAsync(
                    itemId,
                    message.BatchId,
                    message.CustomerId,
                    message.Year,
                    invoice.InvoiceNumber,
                    message.CustomerId);
                
                _logger.LogInformation(" Created item metadata {ItemId} in pending/", itemId);

                // Queue for layout
                await _queueService.SendMessageAsync(QueueNames.LayoutQueue, new LayoutQueueMessage
                {
                    BatchId = message.BatchId,
                    InvoiceJsonPath = jsonPath,
                    InvoiceIndex = i,
                    CustomerId = message.CustomerId,  // Pass customer ID for template selection
                    Year = message.Year
                });

                _logger.LogInformation(" Invoice {Index} saved and queued", i);
            }

            _logger.LogInformation(" Parsed and queued {Count} invoices for batch {BatchId}",
                invoices.Count, message.BatchId);
            
            //  Update status: Parsed
            await _metadataService.UpdateStatusAsync(message.CustomerId, message.Year, message.BatchId, BatchStatus.Parsed);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error parsing batch {BatchId}", message.BatchId);
            
            // Move to failed folder
            await _metadataService.MoveToFailedAsync(
                message.CustomerId,
                message.Year,
                message.BatchId, 
                ex.Message);
        }   
    }
}
