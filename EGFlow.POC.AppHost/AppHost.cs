var builder = DistributedApplication.CreateBuilder(args);

//here we can set connection strings for storage emulators or real cloud services

var blobConnectionString = "UseDevelopmentStorage=true";
var queueConnectionString = "UseDevelopmentStorage=true";



// API Service
var api = builder.AddProject<Projects.EGFlow_API>("egflow-api")
    .WithEnvironment("ConnectionStrings__blobs", blobConnectionString)
    .WithEnvironment("ConnectionStrings__queues", queueConnectionString)
    .WithExternalHttpEndpoints();

// Mapper Worker
var mapper = builder.AddProject<Projects.EGFlow_Mapper>("egflow-mapper")
    .WithEnvironment("ConnectionStrings__blobs", blobConnectionString)
    .WithEnvironment("ConnectionStrings__queues", queueConnectionString);

// Parser Worker
var parser = builder.AddProject<Projects.EGFlow_Parser>("egflow-parser")
    .WithEnvironment("ConnectionStrings__blobs", blobConnectionString)
    .WithEnvironment("ConnectionStrings__queues", queueConnectionString);

// Layout Worker
var layout = builder.AddProject<Projects.EGFlow_Layout>("egflow-layout")
    .WithEnvironment("ConnectionStrings__blobs", blobConnectionString)
    .WithEnvironment("ConnectionStrings__queues", queueConnectionString);

// Delivery Worker
var delivery = builder.AddProject<Projects.EGFlow_Delivery>("egflow-delivery")
    .WithEnvironment("ConnectionStrings__blobs", blobConnectionString)
    .WithEnvironment("ConnectionStrings__queues", queueConnectionString);

// Dashboard
var dashboard = builder.AddProject<Projects.EGFlow_Dashboard>("egflow-dashboard")
    .WithEnvironment("ConnectionStrings__blobs", blobConnectionString)
    .WithExternalHttpEndpoints();

builder.Build().Run();