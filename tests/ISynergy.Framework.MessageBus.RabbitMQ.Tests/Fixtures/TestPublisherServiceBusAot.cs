using System.Text.Json.Serialization.Metadata;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;

/// <summary>
/// Concrete publisher using the AOT-safe source-generated serialization constructor.
/// </summary>
internal class TestPublisherServiceBusAot : PublisherServiceBus<TestMessage, RabbitMQPublisherOptions>
{
    public TestPublisherServiceBusAot(
        IOptions<RabbitMQPublisherOptions> options,
        ILogger<PublisherServiceBus<TestMessage, RabbitMQPublisherOptions>> logger,
        JsonTypeInfo<TestMessage> jsonTypeInfo)
        : base(options, logger, jsonTypeInfo)
    {
    }
}
