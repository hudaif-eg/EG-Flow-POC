namespace EGFlow.API.Models;

/// <summary>
/// Form data model for creating an organization with file uploads
/// </summary>
public class OrganizationCreateFormData
{
    /// <summary>
    /// Organization name (required)
    /// </summary>
    public string OrganizationName { get; set; } = string.Empty;

    /// <summary>
    /// Organization number/registration number
    /// </summary>
    public string? OrganizationNumber { get; set; }

    /// <summary>
    /// Country code (default: SE)
    /// </summary>
    public string Country { get; set; } = "SE";

    /// <summary>
    /// XML format identifier for batch processing
    /// </summary>
    public string? XmlFormat { get; set; }

    /// <summary>
    /// XML file encoding (e.g., UTF-8, ISO-8859-1, Windows-1252)
    /// </summary>
    public string? XmlEncoding { get; set; }

    // Contact Info Properties
    public string? ContactName { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Street { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? CountryCode { get; set; }

    // Branding Properties
    public string? PrimaryColor { get; set; }
    public string? SecondaryColor { get; set; }
    public string? LogoUrl { get; set; }

    // Dispatch Config Properties
    public bool EnableEmail { get; set; } = true;
    public bool EnableSms { get; set; } = false;
    public bool EnableLetter { get; set; } = false;

    // Template File Uploads (all optional)
    public IFormFile? TemplateInvoice { get; set; }
    public IFormFile? TemplateEmail { get; set; }
    public IFormFile? TemplateLetter { get; set; }
    public IFormFile? TemplateSms { get; set; }
}
