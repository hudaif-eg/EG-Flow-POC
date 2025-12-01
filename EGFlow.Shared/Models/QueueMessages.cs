namespace EGFlow.Shared.Models;

// ========== NEW ARCHITECTURE QUEUE MESSAGES ==========

/// <summary>
/// Base message for all queue messages with retry support
/// </summary>
public abstract class QueueMessageBase
{
    public string MessageId { get; set; } = Guid.NewGuid().ToString();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int AttemptCount { get; set; } = 0;
    public DateTime? LastAttemptAt { get; set; }
    public string? LastError { get; set; }
}

/// <summary>
/// Message for batch-files queue
/// Sent from API to BatchFiles Worker
/// </summary>
public class BatchFileMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string OrgId { get; set; } = string.Empty;
    public string XmlBlobPath { get; set; } = string.Empty; // Path to XML in blob storage
    public int Year { get; set; } = DateTime.UtcNow.Year;
}

/// <summary>
/// Message for batch-file-items queue
/// Sent from BatchFiles Worker to BatchFileItem Worker
/// </summary>
public class BatchFileItemMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public string OrgId { get; set; } = string.Empty;
    public string JsonBlobPath { get; set; } = string.Empty; // Path to item JSON in blob
    public int Year { get; set; } = DateTime.UtcNow.Year;
}

/// <summary>
/// Message for pdf-generation queue
/// Sent from BatchFileItem Worker to DocGenerator Worker
/// </summary>
public class PdfGenerationMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public string OrgId { get; set; } = string.Empty;
    public string JsonBlobPath { get; set; } = string.Empty; // Path to item JSON
    public string TemplateName { get; set; } = string.Empty; // Template file name
    public int Year { get; set; } = DateTime.UtcNow.Year;
}

/// <summary>
/// Message for delivery queue
/// Sent from DocGenerator Worker to Delivery Worker
/// </summary>
public class DeliveryMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public string OrgId { get; set; } = string.Empty;
    public string PdfBlobPath { get; set; } = string.Empty; // Path to generated PDF
    public string JsonBlobPath { get; set; } = string.Empty; // Path to item JSON (for metadata)
    public string PreferredDistribution { get; set; } = string.Empty; // email, sms, digital-mailbox, postal
    public int Year { get; set; } = DateTime.UtcNow.Year;
    
    // Delivery-specific fields (extracted from JSON for convenience)
    public string? RecipientEmail { get; set; }
    public string? RecipientPhone { get; set; }
    public decimal? InvoiceAmount { get; set; }
    public string? InvoiceCurrency { get; set; }
}


// ========== OLD ARCHITECTURE (DEPRECATED - Keep for backward compatibility) ==========

[Obsolete("Use BatchFileMessage instead")]
public class MapperQueueMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string OriginalXmlPath { get; set; } = string.Empty;
    public int Year { get; set; } = DateTime.UtcNow.Year;
}

[Obsolete("Use BatchFileItemMessage instead")]
public class ParserQueueMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string StandardXmlPath { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public int Year { get; set; } = DateTime.UtcNow.Year;
}

[Obsolete("Use PdfGenerationMessage instead")]
public class LayoutQueueMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string InvoiceJsonPath { get; set; } = string.Empty;
    public int InvoiceIndex { get; set; }
    public string CustomerId { get; set; } = string.Empty;  
    public string? TemplateId { get; set; }
    public int Year { get; set; } = DateTime.UtcNow.Year;
}

[Obsolete("Use DeliveryMessage instead")]
public class DeliveryQueueMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string InvoicePdfPath { get; set; } = string.Empty;
    public int InvoiceIndex { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public int Year { get; set; } = DateTime.UtcNow.Year;
    
    public string? CustomerName { get; set; }
    public string? PostalCode { get; set; }
    public string? City { get; set; }
}
