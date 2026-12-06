using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;

/// <summary>
/// Concrete publisher that exposes the protected PublisherServiceBus constructor for testing.
/// </summary>
internal class TestPublisherServiceBus : PublisherServiceBus<TestMessage, RabbitMQPublisherOptions>
{
    [RequiresUnreferencedCode("Uses the reflection-based base constructor; use the JsonTypeInfo<T> overload when trimming.")]
    [RequiresDynamicCode("Uses the reflection-based base constructor; use the JsonTypeInfo<T> overload when publishing with Native AOT.")]
    public TestPublisherServiceBus(
        IOptions<RabbitMQPublisherOptions> options,
        ILogger<PublisherServiceBus<TestMessage, RabbitMQPublisherOptions>> logger)
        : base(options, logger)
    {
    }
}
