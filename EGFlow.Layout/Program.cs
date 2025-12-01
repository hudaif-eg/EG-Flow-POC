using EGFlow.Layout;
using EGFlow.Layout.Services;
using EGFlow.Shared.Extensions;
using EGFlow.Shared.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddEGFlowSharedServices();

// Shared services
builder.Services.AddHttpClient<IDocumentGeneratorService, DocumentGeneratorService>();
builder.Services.AddSingleton<ITemplateEngine, TemplateEngine>();
builder.Services.AddSingleton<IPdfGeneratorService, PdfGeneratorService>();

// OLD Architecture
// builder.Services.AddHostedService<Worker>(); // OLD worker - commented out

// NEW Architecture
builder.Services.AddSingleton<IDocGeneratorProcessor, DocGeneratorProcessor>();
builder.Services.AddHostedService<DocGeneratorWorker>(); // NEW worker

var host = builder.Build();
host.Run();