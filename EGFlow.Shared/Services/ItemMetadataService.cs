using EGFlow.Shared.Constants;
using EGFlow.Shared.Models;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace EGFlow.Shared.Services;

/// <summary>
/// Service for managing individual item (invoice/document) metadata
/// Tracks items through: pending → processing → delivered/failed
/// Stored in: {org-id}-metadata-{year}/items/{batchId}/{status}/{itemId}.json
/// </summary>
public interface IItemMetadataService
{
    Task<ItemMetadata> CreateAsync(string itemId, string batchId, string orgId, int year, string documentRef, string customerId);
    Task UpdateStatusAsync(string orgId, int year, string batchId, string itemId, ItemStatus newStatus, string? errorMessage = null);
    Task UpdateHtmlPathAsync(string orgId, int year, string batchId, string itemId, string htmlPath);
    Task UpdatePdfPathAsync(string orgId, int year, string batchId, string itemId, string pdfPath);
    Task UpdateDeliveryInfoAsync(string orgId, int year, string batchId, string itemId, DeliveryMethod method, string? trackingId = null);
    Task<ItemMetadata?> GetAsync(string orgId, int year, string batchId, string itemId, ItemStatus? status = null);
    Task<List<ItemMetadata>> GetBatchItemsAsync(string orgId, int year, string batchId, ItemStatus? status = null);
}

public class ItemMetadataService : IItemMetadataService
{
    private readonly IBlobStorageService _blobService;
    private readonly ILogger<ItemMetadataService> _logger;

    public ItemMetadataService(
        IBlobStorageService blobService,
        ILogger<ItemMetadataService> logger)
    {
        _blobService = blobService;
        _logger = logger;
    }

    public async Task<ItemMetadata> CreateAsync(
        string itemId, 
        string batchId, 
        string orgId,
        int year,
        string documentRef, 
        string customerId)
    {
        var metadata = new ItemMetadata
        {
            ItemId = itemId,
            BatchId = batchId,
            OrganizationId = orgId,
            DocumentRef = documentRef,
            CustomerId = customerId,
            Status = ItemStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            LastUpdatedAt = DateTime.UtcNow
        };

        await SaveAsync(orgId, year, batchId, metadata);
        
        _logger.LogDebug("✅ Created item metadata {ItemId} in batch {BatchId}", itemId, batchId);
        
        return metadata;
    }

    public async Task UpdateStatusAsync(
        string orgId,
        int year,
        string batchId, 
        string itemId, 
        ItemStatus newStatus, 
        string? errorMessage = null)
    {
        // Try to find item in current status folders
        var metadata = await FindItemAsync(orgId, year, batchId, itemId);
        if (metadata == null)
        {
            _logger.LogWarning("⚠️ Item metadata not found for {ItemId}", itemId);
            return;
        }

        var oldStatus = metadata.Status;
        metadata.Status = newStatus;
        metadata.ErrorMessage = errorMessage;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        if (newStatus == ItemStatus.Delivered)
        {
            metadata.DeliveredAt = DateTime.UtcNow;
        }

        // Delete from old status folder
        if (oldStatus != newStatus)
        {
            var oldPath = GetItemPath(batchId, itemId, oldStatus);
            var container = ContainerHelper.GetMetadataContainer(orgId, year);
            await _blobService.DeleteAsync(container, oldPath);
        }

        // Save to new status folder
        await SaveAsync(orgId, year, batchId, metadata);
        
        _logger.LogDebug("✅ Updated item {ItemId} status: {OldStatus} → {NewStatus}", 
            itemId, oldStatus, newStatus);
    }

    public async Task UpdateHtmlPathAsync(string orgId, int year, string batchId, string itemId, string htmlPath)
    {
        var metadata = await FindItemAsync(orgId, year, batchId, itemId);
        if (metadata == null) return;

        metadata.HtmlPath = htmlPath;
        metadata.HtmlGeneratedAt = DateTime.UtcNow;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        await SaveAsync(orgId, year, batchId, metadata);
    }

    public async Task UpdatePdfPathAsync(string orgId, int year, string batchId, string itemId, string pdfPath)
    {
        var metadata = await FindItemAsync(orgId, year, batchId, itemId);
        if (metadata == null) return;

        metadata.PdfPath = pdfPath;
        metadata.PdfGeneratedAt = DateTime.UtcNow;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        await SaveAsync(orgId, year, batchId, metadata);
    }

    public async Task UpdateDeliveryInfoAsync(
        string orgId,
        int year,
        string batchId, 
        string itemId, 
        DeliveryMethod method, 
        string? trackingId = null)
    {
        var metadata = await FindItemAsync(orgId, year, batchId, itemId);
        if (metadata == null) return;

        metadata.DeliveryMethod = method;
        metadata.DeliveryTrackingId = trackingId;
        metadata.LastUpdatedAt = DateTime.UtcNow;

        await SaveAsync(orgId, year, batchId, metadata);
    }

    public async Task<ItemMetadata?> GetAsync(
        string orgId,
        int year,
        string batchId, 
        string itemId, 
        ItemStatus? status = null)
    {
        if (status.HasValue)
        {
            return await LoadFromPathAsync(orgId, year, batchId, itemId, status.Value);
        }

        return await FindItemAsync(orgId, year, batchId, itemId);
    }

    public async Task<List<ItemMetadata>> GetBatchItemsAsync(
        string orgId,
        int year,
        string batchId, 
        ItemStatus? status = null)
    {
        var items = new List<ItemMetadata>();
        var container = ContainerHelper.GetMetadataContainer(orgId, year);

        var statusesToCheck = status.HasValue 
            ? new[] { status.Value } 
            : Enum.GetValues<ItemStatus>();

        foreach (var itemStatus in statusesToCheck)
        {
            var folderPath = $"items/{batchId}/{GetStatusFolder(itemStatus)}/";
            
            try
            {
                var blobs = await _blobService.ListBlobsAsync(container, folderPath);

                foreach (var blobPath in blobs)
                {
                    try
                    {
                        var json = await _blobService.DownloadAsStringAsync(container, blobPath);
                        var item = JsonConvert.DeserializeObject<ItemMetadata>(json);
                        if (item != null)
                        {
                            items.Add(item);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to load item from {Path}", blobPath);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "No items in {Folder}", folderPath);
            }
        }

        return items;
    }

    // ========== PRIVATE HELPERS ==========

    private async Task SaveAsync(string orgId, int year, string batchId, ItemMetadata metadata)
    {
        var container = ContainerHelper.GetMetadataContainer(orgId, year);
        var path = GetItemPath(batchId, metadata.ItemId, metadata.Status);
        var json = JsonConvert.SerializeObject(metadata, Formatting.Indented);

        await _blobService.UploadAsync(container, path, json);
    }

    private async Task<ItemMetadata?> FindItemAsync(string orgId, int year, string batchId, string itemId)
    {
        // Try all status folders
        foreach (ItemStatus status in Enum.GetValues<ItemStatus>())
        {
            var metadata = await LoadFromPathAsync(orgId, year, batchId, itemId, status);
            if (metadata != null)
            {
                return metadata;
            }
        }

        return null;
    }

    private async Task<ItemMetadata?> LoadFromPathAsync(
        string orgId,
        int year,
        string batchId, 
        string itemId, 
        ItemStatus status)
    {
        try
        {
            var container = ContainerHelper.GetMetadataContainer(orgId, year);
            var path = GetItemPath(batchId, itemId, status);
            var json = await _blobService.DownloadAsStringAsync(container, path);
            
            return JsonConvert.DeserializeObject<ItemMetadata>(json);
        }
        catch
        {
            return null;
        }
    }

    private string GetItemPath(string batchId, string itemId, ItemStatus status)
    {
        var statusFolder = GetStatusFolder(status);
        return $"items/{batchId}/{statusFolder}/{itemId}.json";
    }

    private string GetStatusFolder(ItemStatus status)
    {
        return status switch
        {
            ItemStatus.Pending => "pending",
            ItemStatus.Processing => "processing",
            ItemStatus.Ready => "ready",
            ItemStatus.Delivered => "delivered",
            ItemStatus.Failed => "failed",
            _ => "pending"
        };
    }
}
