namespace EGFlow.Shared.Models;

/// <summary>
/// Metadata for individual invoice/document items
/// Stored in: {org-id}-data/items/{batchId}/{status}/{itemId}.json
/// </summary>
public class ItemMetadata
{
    public string ItemId { get; set; } = string.Empty;
    public string BatchId { get; set; } = string.Empty;
    public string OrganizationId { get; set; } = string.Empty;
    
    // Document identification
    public string DocumentRef { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    
    // Status tracking
    public ItemStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    
    // File paths
    public string JsonPath { get; set; } = string.Empty;
    public string? HtmlPath { get; set; }
    public string? PdfPath { get; set; }
    
    // Delivery information
    public DeliveryMethod DeliveryMethod { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? DeliveryTrackingId { get; set; }
    
    // Postal delivery specific
    public string? PostalBatchId { get; set; }
    public DateTime? PostalScheduledDate { get; set; }
    
    // Timestamps
    public DateTime CreatedAt { get; set; }
    public DateTime LastUpdatedAt { get; set; }
    
    // Processing times (for metrics)
    public DateTime? HtmlGeneratedAt { get; set; }
    public DateTime? PdfGeneratedAt { get; set; }
}

public enum ItemStatus
{
    Pending,     
    Processing,   
    Ready,        
    Delivered,    
    Failed        
}

public enum DeliveryMethod
{
    Email,
    Postal,
    Portal,         
    Hold         
}
