using EGFlow.Delivery;
using EGFlow.Delivery.Services;
using EGFlow.Shared.Extensions;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

// Add shared services
builder.Services.AddEGFlowSharedServices();

// Add delivery services (Email, SMS, Postal)
builder.Services.AddSingleton<IEmailDeliveryService, EmailDeliveryService>();
builder.Services.AddSingleton<ISmsDeliveryService, SmsDeliveryService>();

// OLD Architecture
// builder.Services.AddHostedService<Worker>(); // OLD worker - commented out

// NEW Architecture
builder.Services.AddHostedService<DeliveryWorker>(); // NEW worker

var host = builder.Build();
host.Run();