using HandlebarsDotNet;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;

namespace EGFlow.Layout.Services;

public interface ITemplateEngine
{
    Task<string> RenderAsync(string template, object data);
}

public class TemplateEngine : ITemplateEngine
{
    private readonly ILogger<TemplateEngine> _logger;
    private readonly IHandlebars _handlebars;

    public TemplateEngine(ILogger<TemplateEngine> logger)
    {
        _logger = logger;
        _handlebars = Handlebars.Create();

        RegisterHelpers();
    }

    private void RegisterHelpers()
    {
        // Helper: Format date
        _handlebars.RegisterHelper("formatDate", (writer, context, parameters) =>
        {
            if (parameters.Length > 0 && parameters[0] is DateTime date)
            {
                writer.WriteSafeString(date.ToString("yyyy-MM-dd"));
            }
        });

        // Helper: Format currency
        _handlebars.RegisterHelper("formatCurrency", (writer, context, parameters) =>
        {
            if (parameters.Length > 0)
            {
                if (parameters[0] is decimal decimalValue)
                {
                    writer.WriteSafeString(decimalValue.ToString("N2"));
                }
                else if (decimal.TryParse(parameters[0]?.ToString(), out var value))
                {
                    writer.WriteSafeString(value.ToString("N2"));
                }
            }
        });
    }

    public async Task<string> RenderAsync(string template, object data)
    {
        try
        {
            var compiledTemplate = _handlebars.Compile(template);
            var result = compiledTemplate(data);

            _logger.LogInformation("Template rendered successfully");

            return await Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rendering template");
            throw;
        }
    }
}