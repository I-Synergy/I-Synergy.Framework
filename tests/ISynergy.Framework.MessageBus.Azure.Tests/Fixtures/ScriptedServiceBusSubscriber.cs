using Azure.Messaging.ServiceBus;
using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.MessageBus.Azure.Tests.Fixtures;

/// <summary>
/// Subscriber whose processing and validation are set per test, and whose processor can be supplied by the test.
/// </summary>
internal sealed class ScriptedServiceBusSubscriber : SubscriberServiceBus<TestMessage, AzureSubscriberOptions>
{
    public ScriptedServiceBusSubscriber(
        IOptions<AzureSubscriberOptions> options,
        ILogger<SubscriberServiceBus<TestMessage, AzureSubscriberOptions>> logger,
        JsonTypeInfo<TestMessage> jsonTypeInfo)
        : base(options, logger, jsonTypeInfo)
    {
    }

    public Func<TestMessage, Task<bool>> Process { get; set; } = _ => Task.FromResult(true);

    public Func<TestMessage, bool> Validate { get; set; } = message => message is not null;

    public Func<ServiceBusProcessor>? ProcessorFactory { get; set; }

    public override Task<bool> ProcessDataAsync(TestMessage queueMessage) => Process(queueMessage);

    public override bool ValidateMessage(TestMessage message) => Validate(message);

    internal override ServiceBusProcessor CreateProcessor(ServiceBusClient client, ServiceBusProcessorOptions options) =>
        ProcessorFactory?.Invoke() ?? base.CreateProcessor(client, options);

    public Task HandleMessageAsync(ProcessMessageEventArgs args) => MessageHandlerAsync(args);

    public Task HandleErrorAsync(ProcessErrorEventArgs args) => ErrorHandlerAsync(args);
}
