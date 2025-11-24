namespace EGFlow.Shared.Models;

/// <summary>
/// Batch metadata 
/// Stored in: {orgId}-data/batches/active/{batchId}.json
/// </summary>
public class BatchMetadata
{
    // Basic Info
    public string BatchId { get; set; } = Guid.NewGuid().ToString();
    public string OrganizationId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public int Year { get; set; } = DateTime.UtcNow.Year;
    
    // Status Tracking
    public BatchStatus Status { get; set; } = BatchStatus.Uploaded;
    public string? ErrorMessage { get; set; }
    
    public string OriginalXmlPath { get; set; } = string.Empty;
    public string OriginalXmlContainer { get; set; } = string.Empty;
    public string? OriginalFormat { get; set; }
    
    public string? StandardXmlPath { get; set; }
    public string? StandardXmlContainer { get; set; }
    public DateTime? TransformedAt { get; set; }
    
    // Processing Statistics
    public int TotalInvoices { get; set; }
    public int ProcessedInvoices { get; set; }
    public int? FailedInvoices { get; set; }
    
    // Timestamps
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
    public DateTime? CompletedAt { get; set; }       
    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Batch processing status
/// </summary>
public enum BatchStatus
{
    Uploaded,            
    Transforming,        
    Transformed,         
    Parsing,            
    Parsed,             
    GeneratingPDFs,      
    Delivering,         
    Complete,            
    Failed              
}