using EGFlow.Shared.Extensions;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddEGFlowSharedServices();

builder.Services.AddControllers();

builder.Services.AddCors();

// Add Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "EGFlow API",
        Version = "v1.0-POC",
        Description = "Document Processing and Distribution API - POC"
    });
    c.EnableAnnotations();
});

var app = builder.Build();

app.MapDefaultEndpoints();

// Configure Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "EGFlow API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();


app.UseCors(policy => 
{
    policy.AllowAnyOrigin()
          .AllowAnyMethod()
          .AllowAnyHeader();
});


app.MapControllers();

// Health check endpoint
app.MapGet("/", () => new
{
    service = "EGFlow API",
    version = "1.0.0-POC",
    status = "Running",
    timestamp = DateTime.UtcNow
})
.WithName("HealthCheck")
.WithTags("Health");

app.Run();