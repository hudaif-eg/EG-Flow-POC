using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EGFlow.Shared.Models.DocumentGenerator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EGFlow.Shared.Services;

/// <summary>
/// Service implementation for EG Document Generator API integration
/// </summary>
public class DocumentGeneratorService : IDocumentGeneratorService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<DocumentGeneratorService> _logger;
    private readonly string _baseUrl;
    private readonly string _authName;
    private readonly string _authToken;

    public DocumentGeneratorService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<DocumentGeneratorService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _baseUrl = configuration["DocumentGeneratorApi:BaseUrl"] 
            ?? throw new InvalidOperationException("DocumentGeneratorApi:BaseUrl not configured");
        _authName = configuration["DocumentGeneratorApi:AuthenticationName"]
            ?? throw new InvalidOperationException("DocumentGeneratorApi:AuthenticationName not configured");
        _authToken = configuration["DocumentGeneratorApi:AuthenticationToken"]
            ?? throw new InvalidOperationException("DocumentGeneratorApi:AuthenticationToken not configured");
        
        // Ensure base URL ends with / to preserve the path when combining with relative URLs
        var baseUrl = _baseUrl.TrimEnd('/') + "/";
        _httpClient.BaseAddress = new Uri(baseUrl);
        _httpClient.DefaultRequestHeaders.Add("AuthenticationName", _authName);
        _httpClient.DefaultRequestHeaders.Add("AuthenticationToken", _authToken);
    }

    public async Task<List<string>> GetAvailableHelpersAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var endpoint = "helpers";
            var fullUrl = new Uri(_httpClient.BaseAddress!, endpoint);
            _logger.LogInformation("Fetching available Handlebars helpers from {Url}", fullUrl);
            
            var response = await _httpClient.GetAsync(endpoint, cancellationToken);
            response.EnsureSuccessStatusCode();
            
            var helpers = await response.Content.ReadFromJsonAsync<List<string>>(cancellationToken);
            
            _logger.LogInformation("Retrieved {Count} Handlebars helpers", helpers?.Count ?? 0);
            return helpers ?? new List<string>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch Handlebars helpers from DocumentGenerator API");
            throw;
        }
    }

    public async Task<byte[]> GeneratePdfFromHtmlAsync(
        string htmlContent,
        PdfGenerateSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var endpoint = "generate/pdf/from/html";
            var fullUrl = new Uri(_httpClient.BaseAddress!, endpoint);
            _logger.LogInformation("Generating PDF from HTML content (length: {Length}) at {Url}", htmlContent.Length, fullUrl);

            var request = new
            {
                HtmlDocument = new
                {
                    Body = htmlContent,
                    Header = (string?)null,
                    Footer = (string?)null
                },
                Settings = settings ?? new PdfGenerateSettings(),
                FileNameSettings = new
                {
                    FileName = "document.pdf",
                    ContentType = "application/pdf"
                }
            };

            var response = await _httpClient.PostAsJsonAsync(endpoint, request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var pdfBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            
            _logger.LogInformation("Generated PDF from HTML, size: {Size} bytes", pdfBytes.Length);
            return pdfBytes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate PDF from HTML");
            throw;
        }
    }

    public async Task<byte[]> GeneratePdfFromTemplateAsync(
        PdfFromTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var endpoint = "generate/pdf/from/template";
            var fullUrl = new Uri(_httpClient.BaseAddress!, endpoint);
            _logger.LogInformation("Generating PDF from template at {Url}", fullUrl);

            var response = await _httpClient.PostAsJsonAsync(endpoint, request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var pdfBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            
            _logger.LogInformation("Generated PDF from template, size: {Size} bytes", pdfBytes.Length);
            return pdfBytes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate PDF from template");
            throw;
        }
    }

    public async Task<TemplateGenerateResponse> GenerateHtmlFromTemplateAsync(
        OutputFromTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var endpoint = "generate/output/from/template";
            var fullUrl = new Uri(_httpClient.BaseAddress!, endpoint);
            _logger.LogInformation("Generating HTML from template at {Url}", fullUrl);

            var response = await _httpClient.PostAsJsonAsync(endpoint, request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<TemplateGenerateResponse>(cancellationToken);
            
            if (result == null)
            {
                throw new InvalidOperationException("Received null response from DocumentGenerator API");
            }

            _logger.LogInformation("Generated HTML from template, body length: {Length}", result.Body.Length);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate HTML from template");
            throw;
        }
    }

    public async Task<string> GenerateStringFromTemplateAsync(
        StringFromTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var endpoint = "generate/string/from/template";
            var fullUrl = new Uri(_httpClient.BaseAddress!, endpoint);
            _logger.LogInformation("Generating string from template at {Url}", fullUrl);

            var response = await _httpClient.PostAsJsonAsync(endpoint, request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<StringGenerateResponse>(cancellationToken);
            
            if (result == null)
            {
                throw new InvalidOperationException("Received null response from DocumentGenerator API");
            }

            _logger.LogInformation("Generated string from template, length: {Length}", result.Output.Length);
            return result.Output;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate string from template");
            throw;
        }
    }
}
