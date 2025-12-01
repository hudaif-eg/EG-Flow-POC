namespace EGFlow.Shared.Constants;

/// <summary>
/// Container and path helpers following Document v4.0 architecture
/// Multi-tenant structure: {orgId}-{type}-{year}
/// </summary>
public static class ContainerHelper
{
    // ========== CONTAINER NAME BUILDERS ==========
    
    /// <summary>
    /// Organization data container: {orgId}-data
    /// Contains: organization.json (permanent metadata only)
    /// </summary>
    public static string GetDataContainer(string orgId) 
        => $"{orgId}-data";
    
    /// <summary>
    /// Metadata container: {orgId}-metadata-{year}
    /// Contains: batches/ (active, completed, failed) and items/ (pending, processing, delivered, failed)
    /// </summary>
    public static string GetMetadataContainer(string orgId, int year) 
        => $"{orgId}-metadata-{year}";
    
    /// <summary>
    /// Batch XMLs container: {orgId}-batches-{year}
    /// Contains: incoming/ (original XMLs), processing/ (standard XMLs)
    /// </summary>
    public static string GetBatchesContainer(string orgId, int year) 
        => $"{orgId}-batches-{year}";
    
    /// <summary>
    /// Documents container: {orgId}-documents-{year}
    /// Contains: batch-items/ (JSONs, HTMLs, PDFs)
    /// </summary>
    public static string GetDocumentsContainer(string orgId, int year) 
        => $"{orgId}-documents-{year}";
    
    /// <summary>
    /// Short-lived documents container: {orgId}-documents-type-{year}
    /// Contains: welcome letters, notifications, and other short-lifecycle documents
    /// </summary>
    public static string GetDocumentsTypeContainer(string orgId, int year) 
        => $"{orgId}-documents-type-{year}";
    
    // ========== PATH BUILDERS ==========
    
    /// <summary>
    /// Paths within containers following Document v4.0 structure
    /// </summary>
    public static class Paths
    {
        // --- Batch XMLs (in {orgId}-batches-{year}) ---
        
        public static string OriginalXml(string batchId) 
            => $"incoming/{batchId}-original.xml";
        
        public static string StandardXml(string batchId) 
            => $"processing/{batchId}-standard.xml";
        
        // --- Batch Metadata (in {orgId}-metadata-{year}) ---
        
        public static string ActiveBatchMetadata(string batchId) 
            => $"batches/active/{batchId}.json";
        
        public static string CompletedBatchMetadata(string batchId) 
            => $"batches/completed/{batchId}.json";
        
        public static string FailedBatchMetadata(string batchId) 
            => $"batches/failed/{batchId}.json";
        
        // --- Item Metadata (in {orgId}-metadata-{year}) ---
        
        public static string PendingItemMetadata(string batchId, string itemId) 
            => $"items/{batchId}/pending/{itemId}.json";
        
        public static string ProcessingItemMetadata(string batchId, string itemId) 
            => $"items/{batchId}/processing/{itemId}.json";
        
        public static string DeliveredItemMetadata(string batchId, string itemId) 
            => $"items/{batchId}/delivered/{itemId}.json";
        
        public static string FailedItemMetadata(string batchId, string itemId) 
            => $"items/{batchId}/failed/{itemId}.json";
        
        // --- Organization Data (in {orgId}-data) ---
        
        public static string MappingConfig() 
            => "xml-mapping-config.json";
        
        public static string OrganizationInfo() 
            => "organization.json";
        
        // --- Documents (in {orgId}-documents-{year}) ---
        
        public static string InvoiceJson(string batchId, string invoiceNumber) 
            => $"batch-items/{batchId}/jsons/{invoiceNumber}.json";
        
        public static string InvoiceHtml(string batchId, string invoiceNumber) 
            => $"batch-items/{batchId}/html/{invoiceNumber}.html";
        
        public static string InvoicePdf(string batchId, string invoiceNumber) 
            => $"batch-items/{batchId}/pdf/{invoiceNumber}.pdf";
        
        // Generic batch items folders
        public static string BatchItemsFolder(string batchId) 
            => $"batch-items/{batchId}";
        
        public static string JsonsFolder(string batchId) 
            => $"batch-items/{batchId}/jsons";
        
        public static string HtmlFolder(string batchId) 
            => $"batch-items/{batchId}/html";
        
        public static string PdfFolder(string batchId) 
            => $"batch-items/{batchId}/pdf";
    }
}

/// <summary>
/// Queue names for new architecture
/// </summary>
public static class QueueNames
{
    // Main processing queues
    public const string BatchFilesQueue = "batch-files";
    public const string BatchFileItemsQueue = "batch-file-items";
    public const string PdfGenerationQueue = "pdf-generation";
    public const string DeliveryQueue = "delivery";
    
    // Poison queues (dead letter queues)
    public const string BatchFilesPoisonQueue = "batch-files-poison";
    public const string BatchFileItemsPoisonQueue = "batch-file-items-poison";
    public const string PdfGenerationPoisonQueue = "pdf-generation-poison";
    public const string DeliveryPoisonQueue = "delivery-poison";
    
    // Retry configuration
    public const int MaxRetryAttempts = 3;
    public static readonly TimeSpan[] RetryDelays = 
    {
        TimeSpan.FromMinutes(1),   // First retry: 1 minute
        TimeSpan.FromMinutes(5),   // Second retry: 5 minutes
        TimeSpan.FromMinutes(15)   // Third retry: 15 minutes
    };
}

/// <summary>
/// Backward compatibility - OLD container names (deprecated)
/// Keep for reference during migration
/// </summary>
[Obsolete("Use ContainerHelper instead for multi-tenant architecture")]
public static class ContainerNames
{
    public const string OriginalXmls = "original-xmls";
    public const string StandardXmls = "standard-xmls";
    public const string InvoiceJsons = "invoice-jsons";
    public const string InvoiceHtmls = "invoice-htmls";
    public const string InvoicePdfs = "invoice-pdfs";
    public const string Templates = "templates";
    public const string BatchMetadata = "batch-metadata";
}