using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.RabbitMQ.Extensions;
using ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Extensions;

[TestClass]
public class ServiceCollectionExtensionsTests
{
    // ------------------------------------------------------------------ //
    // Helpers
    // ------------------------------------------------------------------ //

    private static IConfiguration CreatePublisherConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RabbitMQPublisherOptions:ConnectionString"] = "amqp://localhost",
                ["RabbitMQPublisherOptions:QueueName"] = "test-queue"
            })
            .Build();

    private static IConfiguration CreateSubscriberConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RabbitMQSubscriberOptions:ConnectionString"] = "amqp://localhost",
                ["RabbitMQSubscriberOptions:QueueName"] = "test-queue"
            })
            .Build();

    // ------------------------------------------------------------------ //
    // AddMessageBusRabbitMQPublishIntegration
    // ------------------------------------------------------------------ //

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddMessageBusRabbitMQPublishIntegration_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();
        var result = services.AddRabbitMQMessageBusPublishIntegration<TestMessage>(CreatePublisherConfig());

        Assert.AreSame(services, result);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddMessageBusRabbitMQPublishIntegration_RegistersIPublisherServiceBus()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration<TestMessage>(CreatePublisherConfig());

        var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IPublisherServiceBus<TestMessage>));

        Assert.IsNotNull(descriptor);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddMessageBusRabbitMQPublishIntegration_RegistersAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration<TestMessage>(CreatePublisherConfig());

        var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IPublisherServiceBus<TestMessage>));

        Assert.IsNotNull(descriptor);
        Assert.AreEqual(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddMessageBusRabbitMQPublishIntegration_CalledTwice_DoesNotDuplicate()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration<TestMessage>(CreatePublisherConfig());
        services.AddRabbitMQMessageBusPublishIntegration<TestMessage>(CreatePublisherConfig());

        var count = services.Count(d => d.ServiceType == typeof(IPublisherServiceBus<TestMessage>));

        // TryAddSingleton: only one registration survives.
        Assert.AreEqual(1, count);
    }

    // ------------------------------------------------------------------ //
    // AddMessageBusRabbitMQSubscribeIntegration
    // ------------------------------------------------------------------ //

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddMessageBusRabbitMQSubscribeIntegration_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();
        var result = services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBus>(CreateSubscriberConfig());

        Assert.AreSame(services, result);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddMessageBusRabbitMQSubscribeIntegration_RegistersISubscriberServiceBus()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBus>(CreateSubscriberConfig());

        var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>));

        Assert.IsNotNull(descriptor);
        Assert.IsNotNull(descriptor.ImplementationFactory, "The interface forwards to the registered implementation.");
        Assert.AreEqual(
            typeof(TestSubscriberServiceBus),
            services.Single(d => d.ServiceType == typeof(TestSubscriberServiceBus)).ImplementationType);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddMessageBusRabbitMQSubscribeIntegration_RegistersAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBus>(CreateSubscriberConfig());

        var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>));

        Assert.IsNotNull(descriptor);
        Assert.AreEqual(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddMessageBusRabbitMQSubscribeIntegration_CalledTwice_DoesNotDuplicate()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBus>(CreateSubscriberConfig());
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBus>(CreateSubscriberConfig());

        var count = services.Count(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>));

        Assert.AreEqual(1, count);
    }
}
