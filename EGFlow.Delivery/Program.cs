using EGFlow.Delivery;
using EGFlow.Delivery.Services;
using EGFlow.Shared.Extensions;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

// Add shared services
builder.Services.AddEGFlowSharedServices();

// ⭐ Add delivery services (Email & SMS)
builder.Services.AddSingleton<IEmailDeliveryService, EmailDeliveryService>();
builder.Services.AddSingleton<ISmsDeliveryService, SmsDeliveryService>();

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();