using EGFlow.Mapper;
using EGFlow.Mapper.Services;
using EGFlow.Shared.Extensions;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddEGFlowSharedServices();

// OLD Architecture services (keep for backward compatibility during transition)
builder.Services.AddSingleton<IMappingConfigLoader, MappingConfigLoader>();
builder.Services.AddSingleton<IXmlTransformService, XmlTransformService>();
// builder.Services.AddHostedService<Worker>(); // OLD worker - commented out

// NEW Architecture services
builder.Services.AddSingleton<IBatchFilesProcessor, BatchFilesProcessor>();
builder.Services.AddHostedService<BatchFilesWorker>(); // NEW worker

var host = builder.Build();
host.Run();