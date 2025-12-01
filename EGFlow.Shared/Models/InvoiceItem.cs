using System.Text.Json;
using System.Text.Json.Serialization;

namespace EGFlow.Shared.Models;

/// <summary>
/// Invoice item model - represents individual document in the new architecture
/// Top-level fields: EG Flow understands and uses these
/// Data field: Raw content for template rendering (EG Flow doesn't parse this)
/// </summary>
public class InvoiceItem
{
    // ========== EG FLOW FIELDS (Structured, parsed from XML) ==========
    
    [JsonPropertyName("org-id")]
    public string OrgId { get; set; } = string.Empty;
    
    [JsonPropertyName("org-name")]
    public string OrgName { get; set; } = string.Empty;
    
    [JsonPropertyName("template")]
    public string Template { get; set; } = string.Empty; // e.g., "invoice-template.html"
    
    [JsonPropertyName("invoice-number")]
    public string? InvoiceNumber { get; set; }
    
    [JsonPropertyName("invoice-amount")]
    public decimal? InvoiceAmount { get; set; }
    
    [JsonPropertyName("invoice-currency")]
    public string? InvoiceCurrency { get; set; }
    
    [JsonPropertyName("preferred-distribution")]
    public string PreferredDistribution { get; set; } = "email"; // email, sms, digital-mailbox, postal
    
    [JsonPropertyName("recipient-email")]
    public string? RecipientEmail { get; set; }
    
    [JsonPropertyName("recipient-phone")]
    public string? RecipientPhone { get; set; }
    
    [JsonPropertyName("recipient-name")]
    public string? RecipientName { get; set; }
    
    [JsonPropertyName("due-date")]
    public DateTime? DueDate { get; set; }
    
    [JsonPropertyName("issue-date")]
    public DateTime? IssueDate { get; set; }
    
    // ========== TEMPLATE DATA (Unstructured, for Handlebars rendering) ==========
    
    /// <summary>
    /// Raw data for template rendering
    /// This contains the entire XML document structure
    /// EG Flow doesn't parse this - only the template uses it
    /// </summary>
    [JsonPropertyName("data")]
    public JsonElement Data { get; set; }
    
    // ========== METADATA (Internal tracking) ==========
    
    [JsonPropertyName("batch-id")]
    public string? BatchId { get; set; }
    
    [JsonPropertyName("item-id")]
    public string? ItemId { get; set; }
}

/// <summary>
/// Distribution channel types
/// </summary>
public static class DistributionChannels
{
    public const string Email = "email";
    public const string SMS = "sms";
    public const string DigitalMailbox = "digital-mailbox";
    public const string Postal = "postal";
    public const string Print = "print";
}
