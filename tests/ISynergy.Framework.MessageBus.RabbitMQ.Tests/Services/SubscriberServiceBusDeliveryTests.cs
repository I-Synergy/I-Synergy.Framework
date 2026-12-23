using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using MsOptions = Microsoft.Extensions.Options;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Services;

/// <summary>
/// Settlement rules for one delivery: a failed message is requeued once, a redelivered failure is rejected, and
/// messages that can never succeed are rejected at once.
/// </summary>
[TestClass]
public class SubscriberServiceBusDeliveryTests
{
    private const ulong DeliveryTag = 7;

    private static ScriptedSubscriberServiceBus CreateSubscriber()
    {
        var options = MsOptions.Options.Create(new RabbitMQSubscriberOptions
        {
            ConnectionString = "amqp://localhost",
            QueueName = "test-queue"
        });
        var logger = NullLogger<SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>>.Instance;
        return new ScriptedSubscriberServiceBus(options, logger, TestJsonContext.Default.TestMessage);
    }

    private static BasicDeliverEventArgs Delivery(bool redelivered, byte[]? body = null) =>
        new(
            "consumer",
            DeliveryTag,
            redelivered,
            string.Empty,
            "test-queue",
            new BasicProperties(),
            body ?? JsonSerializer.SerializeToUtf8Bytes(new TestMessage { Content = "payload" }, TestJsonContext.Default.TestMessage),
            CancellationToken.None);

    private static Mock<IChannel> CreateChannel()
    {
        var channel = new Mock<IChannel>();
        channel.Setup(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.CompletedTask);
        channel.Setup(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.CompletedTask);
        return channel;
    }

    [TestMethod]
    public async Task SettleAsync_ProcessingSucceeds_AcksTheDelivery()
    {
        var channel = CreateChannel();

        await CreateSubscriber().SettleAsync(channel.Object, Delivery(redelivered: false));

        channel.Verify(c => c.BasicAckAsync(DeliveryTag, false, It.IsAny<CancellationToken>()), Times.Once);
        channel.Verify(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SettleAsync_ProcessingThrowsOnFirstDelivery_RequeuesOnce()
    {
        var channel = CreateChannel();
        var subscriber = CreateSubscriber();
        subscriber.Process = _ => throw new InvalidOperationException("downstream unavailable");

        await subscriber.SettleAsync(channel.Object, Delivery(redelivered: false));

        channel.Verify(c => c.BasicNackAsync(DeliveryTag, false, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SettleAsync_ProcessingThrowsOnRedelivery_RejectsWithoutRequeue()
    {
        var channel = CreateChannel();
        var subscriber = CreateSubscriber();
        subscriber.Process = _ => throw new InvalidOperationException("downstream unavailable");

        await subscriber.SettleAsync(channel.Object, Delivery(redelivered: true));

        channel.Verify(c => c.BasicNackAsync(DeliveryTag, false, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SettleAsync_ProcessingReturnsFalseOnFirstDelivery_RequeuesOnce()
    {
        var channel = CreateChannel();
        var subscriber = CreateSubscriber();
        subscriber.Process = _ => Task.FromResult(false);

        await subscriber.SettleAsync(channel.Object, Delivery(redelivered: false));

        channel.Verify(c => c.BasicNackAsync(DeliveryTag, false, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SettleAsync_ProcessingReturnsFalseOnRedelivery_RejectsWithoutRequeue()
    {
        var channel = CreateChannel();
        var subscriber = CreateSubscriber();
        subscriber.Process = _ => Task.FromResult(false);

        await subscriber.SettleAsync(channel.Object, Delivery(redelivered: true));

        channel.Verify(c => c.BasicNackAsync(DeliveryTag, false, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SettleAsync_ValidationFailsOnFirstDelivery_RejectsWithoutRequeue()
    {
        // A message that fails validation can never succeed, so it is not requeued.
        var channel = CreateChannel();
        var subscriber = CreateSubscriber();
        var body = JsonSerializer.SerializeToUtf8Bytes<TestMessage?>(null, TestJsonContext.Default.TestMessage);

        await subscriber.SettleAsync(channel.Object, Delivery(redelivered: false, body));

        channel.Verify(c => c.BasicNackAsync(DeliveryTag, false, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SettleAsync_BodyIsNotJson_RejectsWithoutRequeue()
    {
        var channel = CreateChannel();

        await CreateSubscriber().SettleAsync(channel.Object, Delivery(redelivered: false, "not json"u8.ToArray()));

        channel.Verify(c => c.BasicNackAsync(DeliveryTag, false, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SettleAsync_ValidationThrows_RejectsWithoutRequeue()
    {
        var channel = CreateChannel();
        var subscriber = CreateSubscriber();
        subscriber.Validate = _ => throw new NullReferenceException();

        await subscriber.SettleAsync(channel.Object, Delivery(redelivered: false));

        channel.Verify(c => c.BasicNackAsync(DeliveryTag, false, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SettleAsync_DeserializationThrowsNonJsonException_RejectsWithoutRequeue()
    {
        var channel = CreateChannel();
        var options = MsOptions.Options.Create(new RabbitMQSubscriberOptions { ConnectionString = "amqp://localhost", QueueName = "test-queue" });
        var subscriber = new ScriptedSubscriberServiceBus(
            options,
            NullLogger<SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>>.Instance,
            ThrowingTypeInfo());

        await subscriber.SettleAsync(channel.Object, Delivery(redelivered: false, "{}"u8.ToArray()));

        channel.Verify(c => c.BasicNackAsync(DeliveryTag, false, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Test-only type info with a custom factory; the tests are not trimmed or AOT published.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Test-only type info with a custom factory; the tests are not trimmed or AOT published.")]
    private static JsonTypeInfo<TestMessage> ThrowingTypeInfo()
    {
        var typeInfo = JsonTypeInfo.CreateJsonTypeInfo<TestMessage>(new JsonSerializerOptions());
        typeInfo.CreateObject = () => throw new ArgumentNullException("content");
        return typeInfo;
    }
}
