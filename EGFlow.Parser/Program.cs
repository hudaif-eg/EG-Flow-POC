using EGFlow.Parser;
using EGFlow.Parser.Services;
using EGFlow.Shared.Extensions;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();


builder.Services.AddEGFlowSharedServices();

builder.Services.AddSingleton<IXmlParserService, XmlParserService>();

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();