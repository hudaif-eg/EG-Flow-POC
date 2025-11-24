using Azure.Storage.Queues;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace EGFlow.Shared.Services;

public interface IQueueService
{
    Task SendMessageAsync<T>(string queueName, T message);
    Task<T?> ReceiveMessageAsync<T>(string queueName, TimeSpan? visibilityTimeout = null);
    Task DeleteMessageAsync(string queueName, string messageId, string popReceipt);
    Task<int> GetQueueLengthAsync(string queueName);
}

public class QueueService : IQueueService
{
    private readonly QueueServiceClient _queueServiceClient;
    private readonly ILogger<QueueService> _logger;

    public QueueService(IConfiguration configuration, ILogger<QueueService> logger)
    {
        var connectionString = configuration.GetConnectionString("queues")
            ?? "UseDevelopmentStorage=true";

        _queueServiceClient = new QueueServiceClient(connectionString);
        _logger = logger;
    }

    public async Task SendMessageAsync<T>(string queueName, T message)
    {
        try
        {
            var queueClient = _queueServiceClient.GetQueueClient(queueName);
            await queueClient.CreateIfNotExistsAsync();

            var json = JsonConvert.SerializeObject(message);
            await queueClient.SendMessageAsync(json);

            _logger.LogInformation("Sent message to queue {QueueName}", queueName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending message to queue {QueueName}", queueName);
            throw;
        }
    }

    public async Task<T?> ReceiveMessageAsync<T>(string queueName, TimeSpan? visibilityTimeout = null)
    {
        try
        {
            var queueClient = _queueServiceClient.GetQueueClient(queueName);
            await queueClient.CreateIfNotExistsAsync();

            var timeout = visibilityTimeout ?? TimeSpan.FromMinutes(5);
            var response = await queueClient.ReceiveMessageAsync(timeout);

            if (response.Value == null)
                return default;

            var message = response.Value;
            var obj = JsonConvert.DeserializeObject<T>(message.MessageText);

            // Auto-delete after receiving (you can change this behavior)
            await queueClient.DeleteMessageAsync(message.MessageId, message.PopReceipt);

            return obj;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error receiving message from queue {QueueName}", queueName);
            return default;
        }
    }

    public async Task DeleteMessageAsync(string queueName, string messageId, string popReceipt)
    {
        try
        {
            var queueClient = _queueServiceClient.GetQueueClient(queueName);
            await queueClient.DeleteMessageAsync(messageId, popReceipt);

            _logger.LogInformation("Deleted message {MessageId} from queue {QueueName}",
                messageId, queueName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting message from queue {QueueName}", queueName);
            throw;
        }
    }

    public async Task<int> GetQueueLengthAsync(string queueName)
    {
        try
        {
            var queueClient = _queueServiceClient.GetQueueClient(queueName);

            if (!await queueClient.ExistsAsync())
                return 0;

            var properties = await queueClient.GetPropertiesAsync();
            return properties.Value.ApproximateMessagesCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting queue length for {QueueName}", queueName);
            return 0;
        }
    }
}