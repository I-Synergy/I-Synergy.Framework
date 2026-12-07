using System.Text.Json.Serialization.Metadata;
using Azure.Core;
using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Skills.MessageBus.Examples;

#region message-bus.azure-subscriber
/// <summary>Receives OrderPlaced messages from Azure Service Bus.</summary>
public sealed class OrderPlacedAzureSubscriber : SubscriberServiceBus<OrderPlacedMessage, AzureSubscriberOptions>
{
    /// <summary>Initializes a new instance of the subscriber.</summary>
    public OrderPlacedAzureSubscriber(
        IOptions<AzureSubscriberOptions> options,
        ILogger<SubscriberServiceBus<OrderPlacedMessage, AzureSubscriberOptions>> logger,
        JsonTypeInfo<OrderPlacedMessage> jsonTypeInfo,
        TokenCredential? credential = null)
        : base(options, logger, jsonTypeInfo, credential)
    {
    }

    /// <inheritdoc />
    public override bool ValidateMessage(OrderPlacedMessage message) => message.OrderId != Guid.Empty;

    /// <inheritdoc />
    /// <remarks>Return true to complete the message, false to dead-letter it.</remarks>
    public override Task<bool> ProcessDataAsync(OrderPlacedMessage queueMessage) => Task.FromResult(queueMessage.Amount > 0m);
}
#endregion
