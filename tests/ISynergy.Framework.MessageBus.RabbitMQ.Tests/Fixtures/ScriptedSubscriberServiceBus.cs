using System.Text.Json.Serialization.Metadata;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;

/// <summary>
/// Subscriber whose processing and validation behaviour is set per test.
/// </summary>
internal sealed class ScriptedSubscriberServiceBus : SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>
{
    public ScriptedSubscriberServiceBus(
        IOptions<RabbitMQSubscriberOptions> options,
        ILogger<SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>> logger,
        JsonTypeInfo<TestMessage> jsonTypeInfo)
        : base(options, logger, jsonTypeInfo)
    {
    }

    public Func<TestMessage, Task<bool>> Process { get; set; } = _ => Task.FromResult(true);

    public override Task<bool> ProcessDataAsync(TestMessage queueMessage) => Process(queueMessage);

    public Func<TestMessage, bool> Validate { get; set; } = message => message is not null;

    public override bool ValidateMessage(TestMessage message) => Validate(message);

    public Task SettleAsync(IChannel channel, BasicDeliverEventArgs args) => HandleDeliveryAsync(channel, args);
}
