using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace EGFlow.Shared.Services;

/// <summary>
/// Service for managing batch metadata following updated architecture
/// Metadata stored in: {orgId}-metadata-{year}/batches/active|completed|failed/{batchId}.json
/// </summary>
public interface IBatchMetadataService
{
    Task<BatchMetadata> CreateAsync(string batchId, string orgId, string fileName, string originalXmlPath, int year);
    Task UpdateStatusAsync(string orgId, int year, string batchId, BatchStatus status, string? errorMessage = null);
    Task UpdateTransformationInfoAsync(string orgId, int year, string batchId, string standardXmlPath, string standardXmlContainer);
    Task UpdateInvoiceCountAsync(string orgId, int year, string batchId, int totalInvoices);
    Task UpdateProcessedCountAsync(string orgId, int year, string batchId, int processedCount);
    Task<BatchMetadata?> GetAsync(string orgId, int year, string batchId);
    
    // Lifecycle management
    Task MoveToCompletedAsync(string orgId, int year, string batchId);
    Task MoveToFailedAsync(string orgId, int year, string batchId, string errorMessage);
    Task<List<BatchMetadata>> GetActiveBatchesAsync(string orgId, int year);
    Task<List<BatchMetadata>> GetCompletedBatchesAsync(string orgId, int year);
    Task<List<BatchMetadata>> GetFailedBatchesAsync(string orgId, int year);
}

public class BatchMetadataService : IBatchMetadataService
{
    private readonly IBlobStorageService _blobService;
    private readonly ILogger<BatchMetadataService> _logger;

    public BatchMetadataService(
        IBlobStorageService blobService,
        ILogger<BatchMetadataService> logger)
    {
        _blobService = blobService;
        _logger = logger;
    }

    public async Task<BatchMetadata> CreateAsync(
        string batchId, 
        string orgId, 
        string fileName, 
        string originalXmlPath, 
        int year)
    {
        var metadata = new BatchMetadata
        {
            BatchId = batchId,
            OrganizationId = orgId,
            FileName = fileName,
            Year = year,
            Status = BatchStatus.Uploaded,
            OriginalXmlPath = originalXmlPath,
            OriginalXmlContainer = ContainerHelper.GetBatchesContainer(orgId, year),
            UploadedAt = DateTime.UtcNow,
            LastUpdatedAt = DateTime.UtcNow
        };

        await SaveAsync(orgId, year, metadata);
        
        _logger.LogInformation("✅ Created batch metadata for {BatchId} in {OrgId}-metadata-{Year}", batchId, orgId, year);
        
        return metadata;
    }

    public async Task UpdateStatusAsync(
        string orgId,
        int year,
        string batchId, 
        BatchStatus status, 
        string? errorMessage = null)
    {
        var metadata = await GetAsync(orgId, year, batchId);
        if (metadata == null)
        {
            _logger.LogWarning("⚠️ Batch metadata not found for {BatchId}", batchId);
            return;
        }

        metadata.Status = status;
        metadata.ErrorMessage = errorMessage;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        if (status == BatchStatus.Complete)
        {
            metadata.CompletedAt = DateTime.UtcNow;
        }

        await SaveAsync(orgId, year, metadata);
        
        _logger.LogInformation("✅ Updated batch {BatchId} status: {Status}", batchId, status);
    }

    public async Task UpdateTransformationInfoAsync(
        string orgId,
        int year,
        string batchId, 
        string standardXmlPath, 
        string standardXmlContainer)
    {
        var metadata = await GetAsync(orgId, year, batchId);
        if (metadata == null) return;

        metadata.StandardXmlPath = standardXmlPath;
        metadata.StandardXmlContainer = standardXmlContainer;
        metadata.TransformedAt = DateTime.UtcNow;
        metadata.Status = BatchStatus.Transformed;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        await SaveAsync(orgId, year, metadata);
        
        _logger.LogInformation("✅ Updated transformation info for batch {BatchId}", batchId);
    }

    public async Task UpdateInvoiceCountAsync(string orgId, int year, string batchId, int totalInvoices)
    {
        var metadata = await GetAsync(orgId, year, batchId);
        if (metadata == null) return;

        metadata.TotalInvoices = totalInvoices;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        await SaveAsync(orgId, year, metadata);
        
        _logger.LogInformation("✅ Updated batch {BatchId} total invoices: {Count}", batchId, totalInvoices);
    }

    public async Task UpdateProcessedCountAsync(string orgId, int year, string batchId, int processedCount)
    {
        var metadata = await GetAsync(orgId, year, batchId);
        if (metadata == null) return;

        metadata.ProcessedInvoices = processedCount;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        await SaveAsync(orgId, year, metadata);
    }

    public async Task<BatchMetadata?> GetAsync(string orgId, int year, string batchId)
    {
        try
        {
            var container = ContainerHelper.GetMetadataContainer(orgId, year);
            var path = ContainerHelper.Paths.ActiveBatchMetadata(batchId);

            var json = await _blobService.DownloadAsStringAsync(container, path);
            
            return JsonConvert.DeserializeObject<BatchMetadata>(json);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not load batch metadata for {BatchId}", batchId);
            return null;
        }
    }

    private async Task SaveAsync(string orgId, int year, BatchMetadata metadata)
    {
        var container = ContainerHelper.GetMetadataContainer(orgId, year);
        var path = ContainerHelper.Paths.ActiveBatchMetadata(metadata.BatchId);
        var json = JsonConvert.SerializeObject(metadata, Formatting.Indented);

        await _blobService.UploadAsync(container, path, json);
    }

    // ========== LIFECYCLE MANAGEMENT ==========

    public async Task MoveToCompletedAsync(string orgId, int year, string batchId)
    {
        var metadata = await GetAsync(orgId, year, batchId);
        if (metadata == null)
        {
            _logger.LogWarning("⚠️ Batch metadata not found for {BatchId}", batchId);
            return;
        }

        // Update status
        metadata.Status = BatchStatus.Complete;
        metadata.CompletedAt = DateTime.UtcNow;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        // Copy to completed folder
        var container = ContainerHelper.GetMetadataContainer(orgId, year);
        var completedPath = ContainerHelper.Paths.CompletedBatchMetadata(batchId);
        var json = JsonConvert.SerializeObject(metadata, Formatting.Indented);
        await _blobService.UploadAsync(container, completedPath, json);

        // Delete from active folder
        var activePath = ContainerHelper.Paths.ActiveBatchMetadata(batchId);
        await _blobService.DeleteAsync(container, activePath);

        _logger.LogInformation("✅ Moved batch {BatchId} to completed", batchId);
    }

    public async Task MoveToFailedAsync(string orgId, int year, string batchId, string errorMessage)
    {
        var metadata = await GetAsync(orgId, year, batchId);
        if (metadata == null)
        {
            _logger.LogWarning("⚠️ Batch metadata not found for {BatchId}", batchId);
            return;
        }

        // Update status
        metadata.Status = BatchStatus.Failed;
        metadata.ErrorMessage = errorMessage;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        // Copy to failed folder
        var container = ContainerHelper.GetMetadataContainer(orgId, year);
        var failedPath = ContainerHelper.Paths.FailedBatchMetadata(batchId);
        var json = JsonConvert.SerializeObject(metadata, Formatting.Indented);
        await _blobService.UploadAsync(container, failedPath, json);

        // Delete from active folder
        var activePath = ContainerHelper.Paths.ActiveBatchMetadata(batchId);
        await _blobService.DeleteAsync(container, activePath);

        _logger.LogError("❌ Moved batch {BatchId} to failed: {Error}", batchId, errorMessage);
    }

    public async Task<List<BatchMetadata>> GetActiveBatchesAsync(string orgId, int year)
    {
        return await GetBatchesFromFolderAsync(orgId, year, "batches/active/");
    }

    public async Task<List<BatchMetadata>> GetCompletedBatchesAsync(string orgId, int year)
    {
        return await GetBatchesFromFolderAsync(orgId, year, "batches/completed/");
    }

    public async Task<List<BatchMetadata>> GetFailedBatchesAsync(string orgId, int year)
    {
        return await GetBatchesFromFolderAsync(orgId, year, "batches/failed/");
    }

    private async Task<List<BatchMetadata>> GetBatchesFromFolderAsync(string orgId, int year, string folderPath)
    {
        var batches = new List<BatchMetadata>();
        
        try
        {
            var container = ContainerHelper.GetMetadataContainer(orgId, year);
            var blobs = await _blobService.ListBlobsAsync(container, folderPath);

            foreach (var blobPath in blobs)
            {
                try
                {
                    var json = await _blobService.DownloadAsStringAsync(container, blobPath);
                    var batch = JsonConvert.DeserializeObject<BatchMetadata>(json);
                    if (batch != null)
                    {
                        batches.Add(batch);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to load batch from {Path}", blobPath);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to list batches from {Folder}", folderPath);
        }

        return batches;
    }
}
