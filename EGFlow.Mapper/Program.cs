using EGFlow.Mapper;
using EGFlow.Mapper.Services;
using EGFlow.Shared.Extensions;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddEGFlowSharedServices();

builder.Services.AddSingleton<IMappingConfigLoader, MappingConfigLoader>();
builder.Services.AddSingleton<IXmlTransformService, XmlTransformService>();

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();