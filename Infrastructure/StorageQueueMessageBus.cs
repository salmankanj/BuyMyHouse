using Azure.Storage.Queues;
using BuyMyHouse.Domain;
using System.Text;
using System.Text.Json;

namespace BuyMyHouse.Infrastructure;

public sealed class StorageQueueMessageBus : IMessageBus
{
    private readonly QueueClient _client;
    public StorageQueueMessageBus(QueueServiceClient svc, string queueName)
    {
        _client = svc.GetQueueClient(queueName);
        _client.CreateIfNotExists();
    }

    public Task PublishEmailRequestAsync(EmailRequest msg, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(msg);
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        return _client.SendMessageAsync(base64, cancellationToken: ct);
    }
}
