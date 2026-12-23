using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using MsOptions = Microsoft.Extensions.Options;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Services;

/// <summary>
/// Verifies that the publisher refuses plain <c>amqp://</c> connections to non-loopback hosts unless opted in.
/// </summary>
[TestClass]
public class PublisherServiceBusTransportTests
{
    private static TestPublisherServiceBusAot CreatePublisher(string connectionString, bool allowInsecureTransport = false)
    {
        var options = MsOptions.Options.Create(new RabbitMQPublisherOptions
        {
            ConnectionString = connectionString,
            QueueName = "test-queue",
            AllowInsecureTransport = allowInsecureTransport
        });
        var logger = NullLogger<PublisherServiceBus<TestMessage, RabbitMQPublisherOptions>>.Instance;
        return new TestPublisherServiceBusAot(options, logger, TestJsonContext.Default.TestMessage);
    }

    [TestMethod]
    [DataRow("amqp://broker.example.com:5672")]
    [DataRow("AMQP://broker.example.com:5672")]
    [DataRow("amqp://10.20.30.40")]
    public void Constructor_PlainAmqpToRemoteHost_ThrowsArgumentException(string connectionString)
    {
        Assert.ThrowsExactly<ArgumentException>(() => CreatePublisher(connectionString));
    }

    [TestMethod]
    public void Constructor_PlainAmqpWithPassword_ExceptionDoesNotLeakPassword()
    {
        var ex = Assert.ThrowsExactly<ArgumentException>(
            () => CreatePublisher("amqp://guest:S3cretPassw0rd@broker.example.com:5672"));

        Assert.DoesNotContain("S3cretPassw0rd", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("guest:", ex.Message, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Constructor_AmqpsToRemoteHost_Succeeds()
    {
        var publisher = CreatePublisher("amqps://broker.example.com:5671");

        Assert.IsNotNull(publisher);
    }

    [TestMethod]
    [DataRow("amqp://localhost")]
    [DataRow("amqp://127.0.0.1:5672")]
    [DataRow("amqp://[::1]:5672")]
    public void Constructor_PlainAmqpToLoopback_Succeeds(string connectionString)
    {
        var publisher = CreatePublisher(connectionString);

        Assert.IsNotNull(publisher);
    }

    [TestMethod]
    public void Constructor_PlainAmqpToRemoteHostWithOptIn_Succeeds()
    {
        var publisher = CreatePublisher("amqp://broker.example.com:5672", allowInsecureTransport: true);

        Assert.IsNotNull(publisher);
    }

    private static ScriptedSubscriberServiceBus CreateSubscriber(string connectionString, bool allowInsecureTransport = false)
    {
        var options = MsOptions.Options.Create(new RabbitMQSubscriberOptions
        {
            ConnectionString = connectionString,
            QueueName = "test-queue",
            AllowInsecureTransport = allowInsecureTransport
        });
        var logger = NullLogger<SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>>.Instance;
        return new ScriptedSubscriberServiceBus(options, logger, TestJsonContext.Default.TestMessage);
    }

    [TestMethod]
    public void SubscriberConstructor_PlainAmqpToRemoteHost_ThrowsWithoutLeakingThePassword()
    {
        var ex = Assert.ThrowsExactly<ArgumentException>(
            () => CreateSubscriber("amqp://guest:S3cretPassw0rd@broker.example.com:5672"));

        Assert.DoesNotContain("S3cretPassw0rd", ex.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(RabbitMQSubscriberOptions), ex.Message, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("amqps://broker.example.com:5671", false)]
    [DataRow("amqp://localhost", false)]
    [DataRow("amqp://broker.example.com:5672", true)]
    public void SubscriberConstructor_SecureLoopbackOrOptedIn_Succeeds(string connectionString, bool allowInsecureTransport)
    {
        Assert.IsNotNull(CreateSubscriber(connectionString, allowInsecureTransport));
    }
}
