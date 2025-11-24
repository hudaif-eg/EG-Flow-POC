using EGFlow.Shared.Models.DocumentGenerator;
using EGFlow.Shared.Services;
using Microsoft.Extensions.Logging;

namespace EGFlow.Layout.Services;

public interface IPdfGeneratorService
{
    Task<byte[]> GeneratePdfAsync(string html);
}

public class PdfGeneratorService : IPdfGeneratorService
{
    private readonly IDocumentGeneratorService _documentGeneratorService;
    private readonly ILogger<PdfGeneratorService> _logger;

    public PdfGeneratorService(
        IDocumentGeneratorService documentGeneratorService,
        ILogger<PdfGeneratorService> logger)
    {
        _documentGeneratorService = documentGeneratorService;
        _logger = logger;
    }

    public async Task<byte[]> GeneratePdfAsync(string html)
    {
        try
        {
            _logger.LogInformation("Generating PDF using DocumentGenerator API");

            // Use external API for PDF generation
            var settings = new PdfGenerateSettings
            {
                Orientation = "Portrait",
                PageSize = "A4",
                MarginTop = 20,
                MarginRight = 20,
                MarginBottom = 20,
                MarginLeft = 20,
                PrintHtmlBackgrounds = true
            };

            var pdfBytes = await _documentGeneratorService.GeneratePdfFromHtmlAsync(html, settings);

            _logger.LogInformation("PDF generated successfully via external API, size: {Size} bytes", pdfBytes.Length);

            return pdfBytes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating PDF via DocumentGenerator API");
            throw;
        }
    }
}