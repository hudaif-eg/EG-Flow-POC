using EGFlow.Layout;
using EGFlow.Layout.Services;
using EGFlow.Shared.Extensions;
using EGFlow.Shared.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddEGFlowSharedServices();

builder.Services.AddHttpClient<IDocumentGeneratorService, DocumentGeneratorService>();

builder.Services.AddSingleton<ITemplateEngine, TemplateEngine>();
builder.Services.AddSingleton<IPdfGeneratorService, PdfGeneratorService>();

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();