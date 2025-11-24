using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace EGFlow.API.Swagger;

/// <summary>
/// Swagger operation filter to properly handle IFormFile parameters
/// </summary>
public class FileUploadOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var formFileParams = context.ApiDescription.ParameterDescriptions
            .Where(p => p.Type == typeof(IFormFile))
            .ToList();

        if (!formFileParams.Any())
            return;

        // Remove all existing parameters
        operation.Parameters?.Clear();

        // Set request body as multipart/form-data
        operation.RequestBody = new OpenApiRequestBody
        {
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["multipart/form-data"] = new OpenApiMediaType
                {
                    Schema = new OpenApiSchema
                    {
                        Type = "object",
                        Properties = new Dictionary<string, OpenApiSchema>(),
                        Required = new HashSet<string>()
                    }
                }
            }
        };

        // Add all parameters from the action
        foreach (var param in context.ApiDescription.ParameterDescriptions)
        {
            var schema = param.Type == typeof(IFormFile)
                ? new OpenApiSchema { Type = "string", Format = "binary" }
                : new OpenApiSchema { Type = "string" };

            operation.RequestBody.Content["multipart/form-data"].Schema.Properties.Add(
                param.Name,
                schema
            );

            // Mark required parameters
            if (param.IsRequired)
            {
                operation.RequestBody.Content["multipart/form-data"].Schema.Required.Add(param.Name);
            }
        }
    }
}
