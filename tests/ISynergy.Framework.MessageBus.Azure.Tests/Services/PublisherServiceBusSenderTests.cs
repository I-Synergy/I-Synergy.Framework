using System.Text.Json.Serialization.Metadata;
using Azure.Messaging.ServiceBus;
using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using ISynergy.Framework.MessageBus.Azure.Tests.Fixtures;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OptionsX = Microsoft.Extensions.Options.Options;

namespace ISynergy.Framework.MessageBus.Azure.Tests.Services;

/// <summary>
/// The publisher reuses one sender for its lifetime instead of creating a client for every message.
/// </summary>
[TestClass]
public class PublisherServiceBusSenderTests
{
    private const string UnreachableConnectionString =
        "Endpoint=sb://unreachable.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==";

    private sealed class RecordingPublisher(
        IOptions<AzurePublisherOptions> options,
        JsonTypeInfo<TestMessage> jsonTypeInfo,
        ServiceBusSender sender)
        : PublisherServiceBus<TestMessage, AzurePublisherOptions>(options, jsonTypeInfo)
    {
        public int SenderCreations { get; private set; }

        internal override ServiceBusSender CreateSender()
        {
            SenderCreations++;
            return sender;
        }
    }

    [TestMethod]
    public async Task SendMessageAsync_SeveralMessages_CreatesTheSenderOnce()
    {
        var sender = new Mock<ServiceBusSender>();
        var publisher = new RecordingPublisher(
            OptionsX.Create(new AzurePublisherOptions { QueueName = "queue", ConnectionString = UnreachableConnectionString }),
            TestJsonContext.Default.TestMessage,
            sender.Object);

        await publisher.SendMessageAsync(new TestMessage { Tag = "one" }, Guid.Empty);
        await publisher.SendMessageAsync(new TestMessage { Tag = "two" }, Guid.Empty);

        Assert.AreEqual(1, publisher.SenderCreations);
        sender.Verify(s => s.SendMessageAsync(It.IsAny<ServiceBusMessage>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }
}
