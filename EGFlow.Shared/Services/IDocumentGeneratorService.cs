using EGFlow.Shared.Models.DocumentGenerator;

namespace EGFlow.Shared.Services;

/// <summary>
/// Service interface for EG Document Generator API integration
/// </summary>
public interface IDocumentGeneratorService
{
    /// <summary>
    /// Get available Handlebars helpers
    /// </summary>
    Task<List<string>> GetAvailableHelpersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Generate PDF from HTML content
    /// </summary>
    Task<byte[]> GeneratePdfFromHtmlAsync(
        string htmlContent,
        PdfGenerateSettings? settings = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generate PDF from template with data
    /// </summary>
    Task<byte[]> GeneratePdfFromTemplateAsync(
        PdfFromTemplateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generate HTML output from template with data
    /// </summary>
    Task<TemplateGenerateResponse> GenerateHtmlFromTemplateAsync(
        OutputFromTemplateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generate string from template (for email/SMS)
    /// </summary>
    Task<string> GenerateStringFromTemplateAsync(
        StringFromTemplateRequest request,
        CancellationToken cancellationToken = default);
}
