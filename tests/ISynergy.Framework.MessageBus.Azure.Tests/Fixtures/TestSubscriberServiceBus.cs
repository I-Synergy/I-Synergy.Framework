using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.MessageBus.Azure.Tests.Fixtures;

/// <summary>
/// Concrete subscriber that implements the abstract members for testing.
/// </summary>
internal class TestSubscriberServiceBus : SubscriberServiceBus<TestMessage, AzureSubscriberOptions>
{
    [RequiresUnreferencedCode("Uses the reflection-based base constructor; use the JsonTypeInfo<T> overload when trimming.")]
    [RequiresDynamicCode("Uses the reflection-based base constructor; use the JsonTypeInfo<T> overload when publishing with Native AOT.")]
    public TestSubscriberServiceBus(
        IOptions<AzureSubscriberOptions> options,
        ILogger<SubscriberServiceBus<TestMessage, AzureSubscriberOptions>> logger)
        : base(options, logger)
    {
    }

    public override Task<bool> ProcessDataAsync(TestMessage queueMessage) => Task.FromResult(true);

    public override bool ValidateMessage(TestMessage message) => message is not null;
}
