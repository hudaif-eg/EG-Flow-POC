using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace EGFlow.Shared.Services;

/// <summary>
/// Service for managing postal batch optimization
/// Groups invoices for cost-effective postal delivery
/// Stored in: {org-id}-data/postal/{date}-{schedule}.json
/// </summary>
public interface IPostalBatchService
{
    Task<PostalBatch> CreateOrGetBatchAsync(string orgId, DateTime scheduledDate, PostalSchedule schedule);
    Task AddItemToBatchAsync(string orgId, string postalBatchId, PostalBatchItem item);
    Task UpdateStatusAsync(string orgId, string postalBatchId, PostalBatchStatus status);
    Task<PostalBatch?> GetBatchAsync(string orgId, string postalBatchId);
    Task<List<PostalBatch>> GetReadyBatchesAsync(string orgId);
    Task<List<PostalBatch>> GetQueuedBatchesAsync(string orgId, DateTime? forDate = null);
}

public class PostalBatchService : IPostalBatchService
{
    private readonly IBlobStorageService _blobService;
    private readonly ILogger<PostalBatchService> _logger;

    // Configuration
    private const int OptimalBatchSize = 100;  // Items per batch for cost efficiency
    private const int MaxBatchSize = 500;      // Maximum items per batch
    private const decimal CostPerPage = 5.50m; // SEK (postage + printing)

    public PostalBatchService(
        IBlobStorageService blobService,
        ILogger<PostalBatchService> logger)
    {
        _blobService = blobService;
        _logger = logger;
    }

    public async Task<PostalBatch> CreateOrGetBatchAsync(
        string orgId, 
        DateTime scheduledDate, 
        PostalSchedule schedule)
    {
        var postalBatchId = GenerateBatchId(scheduledDate, schedule);
        var existing = await GetBatchAsync(orgId, postalBatchId);

        if (existing != null)
        {
            // Check if batch is full
            if (existing.TotalItems >= MaxBatchSize)
            {
                _logger.LogInformation("Postal batch {BatchId} is full, creating new batch", postalBatchId);
                // Create a new batch for same schedule
                postalBatchId = $"{postalBatchId}-{Guid.NewGuid().ToString("N")[..8]}";
            }
            else
            {
                return existing;
            }
        }

        // Create new postal batch
        var batch = new PostalBatch
        {
            PostalBatchId = postalBatchId,
            OrganizationId = orgId,
            ScheduledDate = scheduledDate,
            Schedule = schedule,
            Status = PostalBatchStatus.Queued,
            CreatedAt = DateTime.UtcNow,
            LastUpdatedAt = DateTime.UtcNow
        };

        await SaveAsync(orgId, batch);
        
        _logger.LogInformation("✅ Created postal batch {BatchId} for {Date} {Schedule}", 
            postalBatchId, scheduledDate.ToString("yyyy-MM-dd"), schedule);

        return batch;
    }

    public async Task AddItemToBatchAsync(
        string orgId, 
        string postalBatchId, 
        PostalBatchItem item)
    {
        var batch = await GetBatchAsync(orgId, postalBatchId);
        if (batch == null)
        {
            _logger.LogWarning("⚠️ Postal batch not found: {BatchId}", postalBatchId);
            return;
        }

        // Add item
        batch.Items.Add(item);
        batch.TotalItems = batch.Items.Count;
        batch.TotalPages += item.PageCount;
        batch.EstimatedCost = batch.TotalPages * CostPerPage;
        batch.LastUpdatedAt = DateTime.UtcNow;

        // Auto-promote to Ready if optimal batch size reached
        if (batch.TotalItems >= OptimalBatchSize && batch.Status == PostalBatchStatus.Queued)
        {
            batch.Status = PostalBatchStatus.Ready;
            _logger.LogInformation("✅ Postal batch {BatchId} reached optimal size ({Count}), marked as Ready", 
                postalBatchId, batch.TotalItems);
        }

        await SaveAsync(orgId, batch);
        
        _logger.LogDebug("Added item {ItemId} to postal batch {BatchId} ({Count}/{Max})", 
            item.ItemId, postalBatchId, batch.TotalItems, MaxBatchSize);
    }

    public async Task UpdateStatusAsync(
        string orgId, 
        string postalBatchId, 
        PostalBatchStatus status)
    {
        var batch = await GetBatchAsync(orgId, postalBatchId);
        if (batch == null) return;

        batch.Status = status;
        batch.LastUpdatedAt = DateTime.UtcNow;

        switch (status)
        {
            case PostalBatchStatus.Printed:
                batch.PrintedAt = DateTime.UtcNow;
                break;
            case PostalBatchStatus.Shipped:
                batch.HandedToPostalServiceAt = DateTime.UtcNow;
                break;
        }

        await SaveAsync(orgId, batch);
        
        _logger.LogInformation("✅ Updated postal batch {BatchId} status: {Status}", postalBatchId, status);
    }

    public async Task<PostalBatch?> GetBatchAsync(string orgId, string postalBatchId)
    {
        try
        {
            var container = ContainerHelper.GetDataContainer(orgId);
            var path = $"postal/{postalBatchId}.json";
            var json = await _blobService.DownloadAsStringAsync(container, path);
            
            return JsonConvert.DeserializeObject<PostalBatch>(json);
        }
        catch
        {
            return null;
        }
    }

    public async Task<List<PostalBatch>> GetReadyBatchesAsync(string orgId)
    {
        return await GetBatchesByStatusAsync(orgId, PostalBatchStatus.Ready);
    }

    public async Task<List<PostalBatch>> GetQueuedBatchesAsync(string orgId, DateTime? forDate = null)
    {
        var batches = await GetBatchesByStatusAsync(orgId, PostalBatchStatus.Queued);

        if (forDate.HasValue)
        {
            batches = batches.Where(b => b.ScheduledDate.Date == forDate.Value.Date).ToList();
        }

        return batches;
    }

    private async Task<List<PostalBatch>> GetBatchesByStatusAsync(string orgId, PostalBatchStatus status)
    {
        var batches = new List<PostalBatch>();
        
        try
        {
            var container = ContainerHelper.GetDataContainer(orgId);
            var blobs = await _blobService.ListBlobsAsync(container, "postal/");

            foreach (var blobPath in blobs)
            {
                try
                {
                    var json = await _blobService.DownloadAsStringAsync(container, blobPath);
                    var batch = JsonConvert.DeserializeObject<PostalBatch>(json);
                    
                    if (batch != null && batch.Status == status)
                    {
                        batches.Add(batch);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to load postal batch from {Path}", blobPath);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to list postal batches for {OrgId}", orgId);
        }

        return batches;
    }

    private async Task SaveAsync(string orgId, PostalBatch batch)
    {
        var container = ContainerHelper.GetDataContainer(orgId);
        var path = $"postal/{batch.PostalBatchId}.json";
        var json = JsonConvert.SerializeObject(batch, Formatting.Indented);

        await _blobService.UploadAsync(container, path, json);
    }

    private string GenerateBatchId(DateTime scheduledDate, PostalSchedule schedule)
    {
        var dateStr = scheduledDate.ToString("yyyyMMdd");
        var scheduleStr = schedule.ToString().ToLower();
        return $"{dateStr}-{scheduleStr}";
    }
}
