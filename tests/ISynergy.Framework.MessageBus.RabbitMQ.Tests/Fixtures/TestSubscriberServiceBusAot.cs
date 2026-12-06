using System.Text.Json.Serialization.Metadata;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;

/// <summary>
/// Concrete subscriber using the AOT-safe source-generated deserialization constructor.
/// ProcessDataAsync returns true; ValidateMessage accepts any non-null message.
/// </summary>
internal class TestSubscriberServiceBusAot : SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>
{
    public TestSubscriberServiceBusAot(
        IOptions<RabbitMQSubscriberOptions> options,
        ILogger<SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>> logger,
        JsonTypeInfo<TestMessage> jsonTypeInfo)
        : base(options, logger, jsonTypeInfo)
    {
    }

    public override Task<bool> ProcessDataAsync(TestMessage queueMessage) =>
        Task.FromResult(true);

    public override bool ValidateMessage(TestMessage message) =>
        message is not null;
}
