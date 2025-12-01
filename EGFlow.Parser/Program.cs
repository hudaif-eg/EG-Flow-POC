using EGFlow.Parser;
using EGFlow.Parser.Services;
using EGFlow.Shared.Extensions;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddEGFlowSharedServices();

// OLD Architecture services
builder.Services.AddSingleton<IXmlParserService, XmlParserService>();
// builder.Services.AddHostedService<Worker>(); // OLD worker - commented out

// NEW Architecture services
builder.Services.AddSingleton<IBatchFileItemProcessor, BatchFileItemProcessor>();
builder.Services.AddHostedService<BatchFileItemWorker>(); // NEW worker

var host = builder.Build();
host.Run();