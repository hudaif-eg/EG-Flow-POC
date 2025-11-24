namespace EGFlow.Shared.Models;

// Base message for all queue messages
public abstract class QueueMessageBase
{
    public string MessageId { get; set; } = Guid.NewGuid().ToString();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int Year { get; set; } = DateTime.UtcNow.Year;   
}
// Message for Mapper Queue
public class MapperQueueMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string OriginalXmlPath { get; set; } = string.Empty;
}

// Message for Parser Queue
public class ParserQueueMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string StandardXmlPath { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;   
}

// Message for Layout Queue
public class LayoutQueueMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string InvoiceJsonPath { get; set; } = string.Empty;
    public int InvoiceIndex { get; set; }
    public string CustomerId { get; set; } = string.Empty;  
    public string? TemplateId { get; set; }  
}

// Message for Delivery Queue
public class DeliveryQueueMessage : QueueMessageBase
{
    public string BatchId { get; set; } = string.Empty;
    public string InvoicePdfPath { get; set; } = string.Empty;
    public int InvoiceIndex { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;   
    

    public string? CustomerName { get; set; }
    public string? PostalCode { get; set; }
    public string? City { get; set; }
}
