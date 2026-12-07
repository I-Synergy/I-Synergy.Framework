using Azure.Messaging.ServiceBus;
using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using ISynergy.Framework.MessageBus.Azure.Tests.Fixtures;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OptionsX = Microsoft.Extensions.Options.Options;

namespace ISynergy.Framework.MessageBus.Azure.Services;

/// <summary>
/// Tests for the send path of <see cref="PublisherServiceBus{TQueueMessage, TOption}"/>.
/// No namespace is reachable from the tests, so a send is built locally and fails at the transport.
/// The failure proves the message reached the Service Bus sender; the body and properties are not observable here.
/// </summary>
[TestClass]
public class PublisherServiceBusSendTests
{
    // The .invalid top-level domain never resolves (RFC 2606), so the send fails on every runner, offline included.
    private const string UnreachableConnectionString =
        "Endpoint=sb://unreachable.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==";

    [TestMethod]
    public void SendMessageAsync_NullMessage_ThrowsArgumentExceptionBeforeSending()
    {
        var publisher = CreatePublisher();

        Assert.ThrowsExactly<ArgumentException>(() => publisher.SendMessageAsync(null!, Guid.Empty));
    }

    [TestMethod]
    public async Task SendMessageAsync_WithoutSessionContentTypeOrTag_FailsAtTransport()
    {
        var publisher = CreatePublisher();
        var message = new TestMessage { ContentType = string.Empty, Tag = string.Empty };

        await Assert.ThrowsExactlyAsync<ServiceBusException>(() => publisher.SendMessageAsync(message, Guid.Empty));
    }

    [TestMethod]
    public async Task SendMessageAsync_WithSessionContentTypeAndTag_FailsAtTransport()
    {
        var publisher = CreatePublisher();
        var message = new TestMessage { ContentType = "application/json", Tag = "Tagged" };

        await Assert.ThrowsExactlyAsync<ServiceBusException>(() => publisher.SendMessageAsync(message, Guid.NewGuid()));
    }

    private static PublisherServiceBus<TestMessage, AzurePublisherOptions> CreatePublisher()
    {
        var options = new AzurePublisherOptions
        {
            QueueName = "queue",
            ConnectionString = UnreachableConnectionString
        };

        return new PublisherServiceBus<TestMessage, AzurePublisherOptions>(
            OptionsX.Create(options),
            TestJsonContext.Default.TestMessage);
    }
}
