using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Sample.MessageBus.Models;
using System.Text.Json.Serialization.Metadata;

namespace Sample.MessageBus.Subscriber;

/// <summary>
/// Receives <see cref="TestDataModel"/> messages from the Azure Service Bus queue and writes each one to the console.
/// </summary>
public sealed class TestDataModelSubscriber : SubscriberServiceBus<TestDataModel, AzureSubscriberOptions>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestDataModelSubscriber"/> class.
    /// </summary>
    /// <param name="options">The Azure subscriber options.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="jsonTypeInfo">The source-generated type info for <see cref="TestDataModel"/>.</param>
    [SuppressMessage("SonarAnalyzer.CSharp", "S6672", Justification = "The base class SubscriberServiceBus<,> requires ILogger<SubscriberServiceBus<,>>; the category cannot be the enclosing type.")]
    public TestDataModelSubscriber(
        IOptions<AzureSubscriberOptions> options,
        ILogger<SubscriberServiceBus<TestDataModel, AzureSubscriberOptions>> logger,
        JsonTypeInfo<TestDataModel> jsonTypeInfo)
        : base(options, logger, jsonTypeInfo)
    {
    }

    /// <inheritdoc />
    public override Task<bool> ProcessDataAsync(TestDataModel queueMessage)
    {
        Console.WriteLine($"Received {queueMessage.Action}: {queueMessage.Data}");
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public override bool ValidateMessage(TestDataModel message)
    {
        if (message is null)
        {
            Console.WriteLine("Rejected an empty message");
            return false;
        }

        return true;
    }
}
