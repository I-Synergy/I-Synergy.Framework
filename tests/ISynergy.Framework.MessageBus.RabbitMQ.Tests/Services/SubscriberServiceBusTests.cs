using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using MsOptions = Microsoft.Extensions.Options;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Services;

[TestClass]
public class SubscriberServiceBusTests
{
    // ------------------------------------------------------------------ //
    // Helpers
    // ------------------------------------------------------------------ //

    private static TestSubscriberServiceBusAot CreateSubscriber(
        string connectionString = "amqp://localhost",
        string queueName = "test-queue")
    {
        var options = MsOptions.Options.Create(new RabbitMQSubscriberOptions
        {
            ConnectionString = connectionString,
            QueueName = queueName
        });
        var logger = NullLogger<SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>>.Instance;
        return new TestSubscriberServiceBusAot(options, logger, TestJsonContext.Default.TestMessage);
    }

    // ------------------------------------------------------------------ //
    // Constructor — argument validation
    // ------------------------------------------------------------------ //

    [TestMethod]
    public void Constructor_EmptyConnectionString_ThrowsArgumentNullException()
    {
        var options = MsOptions.Options.Create(new RabbitMQSubscriberOptions
        {
            ConnectionString = "",
            QueueName = "test-queue"
        });
        var logger = NullLogger<SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>>.Instance;

        Assert.Throws<ArgumentNullException>(() =>
            new TestSubscriberServiceBusAot(options, logger, TestJsonContext.Default.TestMessage));
    }

    [TestMethod]
    public void Constructor_EmptyQueueName_ThrowsArgumentNullException()
    {
        var options = MsOptions.Options.Create(new RabbitMQSubscriberOptions
        {
            ConnectionString = "amqp://localhost",
            QueueName = ""
        });
        var logger = NullLogger<SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>>.Instance;

        Assert.Throws<ArgumentNullException>(() =>
            new TestSubscriberServiceBusAot(options, logger, TestJsonContext.Default.TestMessage));
    }

    [TestMethod]
    public void Constructor_ValidOptions_DoesNotThrow()
    {
        var subscriber = CreateSubscriber();
        Assert.IsNotNull(subscriber);
    }

    // ------------------------------------------------------------------ //
    // Abstract member implementations — test subclass behaviour
    // ------------------------------------------------------------------ //

    [TestMethod]
    public async Task ProcessDataAsync_AnyMessage_ReturnsTrue()
    {
        var subscriber = CreateSubscriber();
        var message = new TestMessage { Content = "hello" };

        var result = await subscriber.ProcessDataAsync(message);

        Assert.IsTrue(result);
    }

    [TestMethod]
    public void ValidateMessage_NonNullMessage_ReturnsTrue()
    {
        var subscriber = CreateSubscriber();
        var message = new TestMessage();

        Assert.IsTrue(subscriber.ValidateMessage(message));
    }

    [TestMethod]
    public void ValidateMessage_NullMessage_ReturnsFalse()
    {
        var subscriber = CreateSubscriber();

        Assert.IsFalse(subscriber.ValidateMessage(null!));
    }

    // ------------------------------------------------------------------ //
    // DisposeAsync — idempotent
    // ------------------------------------------------------------------ //

    [TestMethod]
    public async Task DisposeAsync_CalledTwice_DoesNotThrow()
    {
        var subscriber = CreateSubscriber();
        await subscriber.DisposeAsync();

        // Second dispose must be a no-op (_disposed guard in the service).
        await subscriber.DisposeAsync();
        Assert.IsNotNull(subscriber);
    }
}
