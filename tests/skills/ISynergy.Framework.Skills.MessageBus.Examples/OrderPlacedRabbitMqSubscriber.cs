using System.Text.Json.Serialization.Metadata;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Skills.MessageBus.Examples;

#region message-bus.rabbitmq-subscriber
/// <summary>Receives OrderPlaced messages from RabbitMQ.</summary>
public sealed class OrderPlacedRabbitMqSubscriber : SubscriberServiceBus<OrderPlacedMessage, RabbitMQSubscriberOptions>
{
    /// <summary>Initializes a new instance of the subscriber.</summary>
    public OrderPlacedRabbitMqSubscriber(
        IOptions<RabbitMQSubscriberOptions> options,
        ILogger<SubscriberServiceBus<OrderPlacedMessage, RabbitMQSubscriberOptions>> logger,
        JsonTypeInfo<OrderPlacedMessage> jsonTypeInfo)
        : base(options, logger, jsonTypeInfo)
    {
    }

    /// <inheritdoc />
    public override bool ValidateMessage(OrderPlacedMessage message) => message.OrderId != Guid.Empty;

    /// <inheritdoc />
    /// <remarks>Return true to acknowledge the message. False requeues it once; a second failure rejects it without requeue.</remarks>
    public override Task<bool> ProcessDataAsync(OrderPlacedMessage queueMessage) => Task.FromResult(queueMessage.Amount > 0m);
}
#endregion
