using EGFlow.Shared.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EGFlow.Shared.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddEGFlowSharedServices(this IServiceCollection services)
    {
        services.AddSingleton<IBlobStorageService, BlobStorageService>();
        services.AddSingleton<IQueueService, QueueService>();
        services.AddSingleton<IBatchMetadataService, BatchMetadataService>();
        services.AddSingleton<IItemMetadataService, ItemMetadataService>();
        services.AddSingleton<IPostalBatchService, PostalBatchService>(); 

        return services;
    }
}