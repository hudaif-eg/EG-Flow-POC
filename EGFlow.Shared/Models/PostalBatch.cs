namespace EGFlow.Shared.Models;

/// <summary>
/// Postal batch queue for optimizing print and mail delivery
/// Stored in: {org-id}-data/postal/{date}-{schedule}.json
/// </summary>
public class PostalBatch
{
    public string PostalBatchId { get; set; } = string.Empty;
    public string OrganizationId { get; set; } = string.Empty;
    
    // Scheduling
    public DateTime ScheduledDate { get; set; }  
    public PostalSchedule Schedule { get; set; } 
    public PostalBatchStatus Status { get; set; }
    
    // Items in this postal batch
    public List<PostalBatchItem> Items { get; set; } = new();
    
    // Optimization metrics
    public int TotalItems { get; set; }
    public int TotalPages { get; set; }   
    public decimal EstimatedCost { get; set; }  
    
    // Delivery tracking
    public DateTime? PrintedAt { get; set; }
    public DateTime? HandedToPostalServiceAt { get; set; }
    public string? PostalServiceTrackingId { get; set; }
    
    // Timestamps
    public DateTime CreatedAt { get; set; }
    public DateTime LastUpdatedAt { get; set; }
}

public class PostalBatchItem
{
    public string ItemId { get; set; } = string.Empty;
    public string BatchId { get; set; } = string.Empty;   
    public string DocumentRef { get; set; } = string.Empty;   
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string PdfPath { get; set; } = string.Empty;
    public int PageCount { get; set; } = 1;
    
 
    public string PostalCode { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
}

public enum PostalSchedule
{
    Morning,    
    Afternoon,  
    NextDay,    
    Bulk        
}

public enum PostalBatchStatus
{
    Queued,      
    Ready,       
    Printing,    
    Printed,     
    Shipped,     
    Delivered,   
    Failed          
}
