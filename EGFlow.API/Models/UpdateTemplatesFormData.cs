namespace EGFlow.API.Models;

/// <summary>
/// Form data model for updating organization templates
/// </summary>
public class UpdateTemplatesFormData
{
    /// <summary>
    /// Custom invoice template file (HTML)
    /// </summary>
    public IFormFile? TemplateInvoice { get; set; }

    /// <summary>
    /// Custom email template file (HTML)
    /// </summary>
    public IFormFile? TemplateEmail { get; set; }

    /// <summary>
    /// Custom letter template file (HTML)
    /// </summary>
    public IFormFile? TemplateLetter { get; set; }

    /// <summary>
    /// Custom SMS template file (TXT)
    /// </summary>
    public IFormFile? TemplateSms { get; set; }
}
