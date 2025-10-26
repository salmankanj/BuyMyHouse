using Azure.Messaging.ServiceBus;
using BuyMyHouse.Domain;
using System.Text.Json;

namespace BuyMyHouse.Infrastructure;

public sealed class ServiceBusMessageBus : IMessageBus
{
    private readonly ServiceBusSender _sender;
    public ServiceBusMessageBus(ServiceBusClient client, string emailQueueName) =>
        _sender = client.CreateSender(emailQueueName);

    public Task PublishEmailRequestAsync(EmailRequest msg, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(msg);
        return _sender.SendMessageAsync(new ServiceBusMessage(json), ct);
    }
}
