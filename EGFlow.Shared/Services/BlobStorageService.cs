using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EGFlow.Shared.Services;

public interface IBlobStorageService
{
    Task<string> UploadAsync(string containerName, string blobName, string content);
    Task<string> UploadAsync(string containerName, string blobName, byte[] content);
    Task<string> DownloadAsStringAsync(string containerName, string blobName);
    Task<byte[]> DownloadAsBytesAsync(string containerName, string blobName);
    Task<bool> ExistsAsync(string containerName, string blobName);
    Task DeleteAsync(string containerName, string blobName);
    Task<List<string>> ListBlobsAsync(string containerName, string prefix = "");
    Task<List<string>> ListContainersAsync();
    Task CreateContainerIfNotExistsAsync(string containerName);
}

public class BlobStorageService : IBlobStorageService
{
    private readonly BlobServiceClient _blobServiceClient;
    private readonly ILogger<BlobStorageService> _logger;

    public BlobStorageService(IConfiguration configuration, ILogger<BlobStorageService> logger)
    {
        var connectionString = configuration.GetConnectionString("blobs")
            ?? "UseDevelopmentStorage=true";

        _blobServiceClient = new BlobServiceClient(connectionString);
        _logger = logger;
    }

    public async Task CreateContainerIfNotExistsAsync(string containerName)
    {
        try
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
            await containerClient.CreateIfNotExistsAsync();
            _logger.LogInformation("Container {ContainerName} ready", containerName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating container {ContainerName}", containerName);
            throw;
        }
    }

    public async Task<string> UploadAsync(string containerName, string blobName, string content)
    {
        try
        {
            await CreateContainerIfNotExistsAsync(containerName);

            var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
            var blobClient = containerClient.GetBlobClient(blobName);

            await blobClient.UploadAsync(
                BinaryData.FromString(content),
                overwrite: true);

            _logger.LogInformation("Uploaded blob {BlobName} to {ContainerName}",
                blobName, containerName);

            return blobClient.Uri.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading blob {BlobName}", blobName);
            throw;
        }
    }

    public async Task<string> UploadAsync(string containerName, string blobName, byte[] content)
    {
        try
        {
            await CreateContainerIfNotExistsAsync(containerName);

            var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
            var blobClient = containerClient.GetBlobClient(blobName);

            await blobClient.UploadAsync(
                new BinaryData(content),
                overwrite: true);

            _logger.LogInformation("Uploaded blob {BlobName} to {ContainerName}",
                blobName, containerName);

            return blobClient.Uri.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading blob {BlobName}", blobName);
            throw;
        }
    }

    public async Task<string> DownloadAsStringAsync(string containerName, string blobName)
    {
        try
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
            var blobClient = containerClient.GetBlobClient(blobName);

            // If blob doesn't exist, return empty string (caller can treat as missing)
            var exists = await blobClient.ExistsAsync();
            if (!exists)
            {
                _logger.LogDebug("Blob not found {BlobName} in {ContainerName}", blobName, containerName);
                return string.Empty;
            }

            var response = await blobClient.DownloadContentAsync();
            return response.Value.Content.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading blob {BlobName}", blobName);
            throw;
        }
    }

    public async Task<byte[]> DownloadAsBytesAsync(string containerName, string blobName)
    {
        try
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
            var blobClient = containerClient.GetBlobClient(blobName);

            // If blob doesn't exist, return empty byte array (caller can treat as missing)
            var exists = await blobClient.ExistsAsync();
            if (!exists)
            {
                _logger.LogDebug("Blob not found {BlobName} in {ContainerName}", blobName, containerName);
                return Array.Empty<byte>();
            }

            var response = await blobClient.DownloadContentAsync();
            return response.Value.Content.ToArray();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading blob {BlobName}", blobName);
            throw;
        }
    }

    public async Task<bool> ExistsAsync(string containerName, string blobName)
    {
        try
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
            var blobClient = containerClient.GetBlobClient(blobName);

            return await blobClient.ExistsAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking blob existence {BlobName}", blobName);
            return false;
        }
    }

    public async Task DeleteAsync(string containerName, string blobName)
    {
        try
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
            var blobClient = containerClient.GetBlobClient(blobName);

            await blobClient.DeleteIfExistsAsync();
            
            _logger.LogDebug("Deleted blob {BlobName} from {ContainerName}", blobName, containerName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting blob {BlobName}", blobName);
            throw;
        }
    }

    public async Task<List<string>> ListBlobsAsync(string containerName, string prefix = "")
    {
        try
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
            var blobs = new List<string>();

            await foreach (var blobItem in containerClient.GetBlobsAsync(prefix: prefix))
            {
                blobs.Add(blobItem.Name);
            }

            return blobs;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing blobs in {ContainerName}", containerName);
            return new List<string>();
        }
    }

    public async Task<List<string>> ListContainersAsync()
    {
        try
        {
            var containers = new List<string>();

            await foreach (var containerItem in _blobServiceClient.GetBlobContainersAsync())
            {
                containers.Add(containerItem.Name);
            }

            return containers;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing containers");
            return new List<string>();
        }
    }
}