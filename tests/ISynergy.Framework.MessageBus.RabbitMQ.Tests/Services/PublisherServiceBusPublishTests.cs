using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Services;

/// <summary>
/// Publish arguments: the message is published mandatory so an unroutable message is returned, not dropped.
/// </summary>
[TestClass]
public class PublisherServiceBusPublishTests
{
    private static readonly ReadOnlyMemory<byte> Body = "{}"u8.ToArray();

    [TestMethod]
    public async Task PublishAsync_RoutableMessage_PublishesMandatory()
    {
        var channel = new Mock<IChannel>();
        channel.Setup(c => c.BasicPublishAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<BasicProperties>(),
                It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.CompletedTask);

        await PublisherServiceBus<TestMessage, RabbitMQPublisherOptions>.PublishAsync(
            channel.Object, string.Empty, "test-queue", new BasicProperties(), Body, "test-queue", NullLogger.Instance);

        channel.Verify(c => c.BasicPublishAsync(
            string.Empty, "test-queue", true, It.IsAny<BasicProperties>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task PublishAsync_UnroutableMessage_ThrowsInsteadOfDropping()
    {
        var channel = new Mock<IChannel>();
        channel.Setup(c => c.BasicPublishAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<BasicProperties>(),
                It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PublishException(1, isReturn: true));

        var exception = await Assert.ThrowsExactlyAsync<PublishException>(() =>
            PublisherServiceBus<TestMessage, RabbitMQPublisherOptions>.PublishAsync(
                channel.Object, string.Empty, "missing-queue", new BasicProperties(), Body, "missing-queue", NullLogger.Instance));

        Assert.IsTrue(exception.IsReturn);
    }
}
