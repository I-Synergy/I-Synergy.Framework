using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.RabbitMQ.Extensions;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Services.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Extensions;

/// <summary>
/// Tests how the RabbitMQ integration binds its options and wires the publisher and subscriber. The container is built
/// and the subscriber is resolved, which runs its constructor; the constructors only validate the options, so no
/// connection to a broker is made.
/// </summary>
[TestClass]
public class ServiceCollectionExtensionsOptionsTests
{
    private static IConfiguration CreateConfiguration(string section, string prefix = "") =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{prefix}{section}:ConnectionString"] = "amqp://guest:guest@broker:5672",
                [$"{prefix}{section}:QueueName"] = "orders",
                [$"{prefix}{section}:ExchangeName"] = "orders-exchange",
                [$"{prefix}{section}:ExchangeType"] = "fanout",
                // The broker is remote and plain amqp://, so the test opts in explicitly (see PublisherServiceBusTransportTests).
                [$"{prefix}{section}:AllowInsecureTransport"] = "true"
            })
            .Build();

    private static ServiceProvider BuildProvider(IServiceCollection services)
    {
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    // ------------------------------------------------------------------ //
    // Publish integration with a JsonTypeInfo
    // ------------------------------------------------------------------ //

    [TestMethod]
    public void AddRabbitMQMessageBusPublishIntegration_JsonTypeInfo_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddRabbitMQMessageBusPublishIntegration(
            CreateConfiguration(nameof(RabbitMQPublisherOptions)), TestJsonContext.Default.TestMessage);

        Assert.AreSame(services, result);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusPublishIntegration_JsonTypeInfo_BindsAllPublisherOptions()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration(
            CreateConfiguration(nameof(RabbitMQPublisherOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQPublisherOptions>>().Value;

        Assert.AreEqual("amqp://guest:guest@broker:5672", options.ConnectionString);
        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual("orders-exchange", options.ExchangeName);
        Assert.AreEqual("fanout", options.ExchangeType);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusPublishIntegration_ExchangeKeysMissing_KeepsDefaultExchange()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{nameof(RabbitMQPublisherOptions)}:ConnectionString"] = "amqp://localhost",
                [$"{nameof(RabbitMQPublisherOptions)}:QueueName"] = "orders"
            })
            .Build();
        services.AddRabbitMQMessageBusPublishIntegration(configuration, TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQPublisherOptions>>().Value;

        Assert.AreEqual(string.Empty, options.ExchangeName);
        Assert.AreEqual(global::RabbitMQ.Client.ExchangeType.Direct, options.ExchangeType);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusPublishIntegration_JsonTypeInfoWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration(
            CreateConfiguration(nameof(RabbitMQPublisherOptions), "Orders:"), TestJsonContext.Default.TestMessage, "Orders:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQPublisherOptions>>().Value;

        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual("fanout", options.ExchangeType);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusPublishIntegration_JsonTypeInfoWithPrefix_IgnoresUnprefixedSection()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration(
            CreateConfiguration(nameof(RabbitMQPublisherOptions)), TestJsonContext.Default.TestMessage, "Orders:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQPublisherOptions>>().Value;

        Assert.AreEqual(string.Empty, options.QueueName);
        Assert.AreEqual(string.Empty, options.ConnectionString);
    }

    [TestMethod]
    public async Task AddRabbitMQMessageBusPublishIntegration_JsonTypeInfo_ResolvesOneSingletonPublisher()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration(
            CreateConfiguration(nameof(RabbitMQPublisherOptions)), TestJsonContext.Default.TestMessage);
        await using var provider = BuildProvider(services);

        var first = provider.GetRequiredService<IPublisherServiceBus<TestMessage>>();
        var second = provider.GetRequiredService<IPublisherServiceBus<TestMessage>>();

        Assert.AreSame(first, second);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusPublishIntegration_JsonTypeInfoWithoutQueueName_ThrowsWhenResolved()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{nameof(RabbitMQPublisherOptions)}:ConnectionString"] = "amqp://localhost"
            })
            .Build();
        services.AddRabbitMQMessageBusPublishIntegration(configuration, TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        Assert.ThrowsExactly<ArgumentNullException>(
            () => provider.GetRequiredService<IPublisherServiceBus<TestMessage>>());
    }

    // ------------------------------------------------------------------ //
    // Publish integration, reflection-based
    // ------------------------------------------------------------------ //

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public async Task AddRabbitMQMessageBusPublishIntegration_Reflection_BindsOptionsAndResolvesPublisher()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration<TestMessage>(CreateConfiguration(nameof(RabbitMQPublisherOptions)));
        await using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQPublisherOptions>>().Value;
        var publisher = provider.GetRequiredService<IPublisherServiceBus<TestMessage>>();

        Assert.AreEqual("orders-exchange", options.ExchangeName);
        Assert.IsNotNull(publisher);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddRabbitMQMessageBusPublishIntegration_ReflectionWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration<TestMessage>(
            CreateConfiguration(nameof(RabbitMQPublisherOptions), "Billing:"), "Billing:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQPublisherOptions>>().Value;

        Assert.AreEqual("amqp://guest:guest@broker:5672", options.ConnectionString);
    }

    // ------------------------------------------------------------------ //
    // Subscribe integration, AOT-safe (JsonTypeInfo)
    // ------------------------------------------------------------------ //

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions)), TestJsonContext.Default.TestMessage);

        Assert.AreSame(services, result);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_BindsAllSubscriberOptions()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQSubscriberOptions>>().Value;

        Assert.AreEqual("amqp://guest:guest@broker:5672", options.ConnectionString);
        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual("orders-exchange", options.ExchangeName);
        Assert.AreEqual("fanout", options.ExchangeType);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfoWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions), "Orders:"), TestJsonContext.Default.TestMessage, "Orders:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQSubscriberOptions>>().Value;

        Assert.AreEqual("orders", options.QueueName);
    }

    [TestMethod]
    public async Task AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_ResolvesSubscriberAsConcreteImplementation()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions)), TestJsonContext.Default.TestMessage);
        await using var provider = BuildProvider(services);

        var subscriber = provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>();

        Assert.IsInstanceOfType<TestSubscriberServiceBusAot>(subscriber);
        Assert.AreSame(subscriber, provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_RegistersSubscriberAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions)), TestJsonContext.Default.TestMessage);

        var descriptor = services.Single(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>));

        Assert.AreEqual(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.IsNotNull(descriptor.ImplementationFactory, "The interface forwards to the registered implementation.");
        Assert.AreEqual(
            ServiceLifetime.Singleton,
            services.Single(d => d.ServiceType == typeof(TestSubscriberServiceBusAot)).Lifetime);
    }

    [TestMethod]
    public async Task AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_ResolvesConcreteAndInterfaceToSameSingleton()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions)), TestJsonContext.Default.TestMessage);
        await using var provider = BuildProvider(services);

        var concrete = provider.GetRequiredService<TestSubscriberServiceBusAot>();

        Assert.AreSame(concrete, provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
        Assert.AreSame(concrete, provider.GetRequiredService<TestSubscriberServiceBusAot>());
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_RegistersJsonTypeInfoAsSingleton()
    {
        var services = new ServiceCollection();
        var jsonTypeInfo = TestJsonContext.Default.TestMessage;
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions)), jsonTypeInfo);
        using var provider = BuildProvider(services);

        var descriptor = services.Single(d => d.ServiceType == typeof(JsonTypeInfo<TestMessage>));

        Assert.AreEqual(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.AreSame(jsonTypeInfo, provider.GetRequiredService<JsonTypeInfo<TestMessage>>());
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_CalledTwice_KeepsOneSubscriberRegistration()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(nameof(RabbitMQSubscriberOptions));

        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(configuration, TestJsonContext.Default.TestMessage);
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(configuration, TestJsonContext.Default.TestMessage);

        Assert.ContainsSingle(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>), services);
        Assert.ContainsSingle(d => d.ServiceType == typeof(JsonTypeInfo<TestMessage>), services);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_ExchangeKeysMissing_KeepsDefaultExchange()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{nameof(RabbitMQSubscriberOptions)}:QueueName"] = "orders"
            })
            .Build();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(configuration, TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQSubscriberOptions>>().Value;

        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual(string.Empty, options.ExchangeName);
        Assert.AreEqual(global::RabbitMQ.Client.ExchangeType.Direct, options.ExchangeType);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_AbstractImplementation_ThrowsArgumentException()
    {
        var services = new ServiceCollection();

        Assert.ThrowsExactly<ArgumentException>(() =>
            services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>>(
                CreateConfiguration(nameof(RabbitMQSubscriberOptions)), TestJsonContext.Default.TestMessage));
    }

    // ------------------------------------------------------------------ //
    // Subscribe integration, reflection-based
    // ------------------------------------------------------------------ //

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public async Task AddRabbitMQMessageBusSubscribeIntegration_Reflection_ResolvesSubscriberAndBindsOptions()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBus>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions)));
        await using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQSubscriberOptions>>().Value;
        var subscriber = provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>();

        Assert.IsInstanceOfType<TestSubscriberServiceBus>(subscriber);
        Assert.AreEqual("fanout", options.ExchangeType);
        Assert.AreEqual(
            ServiceLifetime.Singleton,
            services.Single(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>)).Lifetime);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddRabbitMQMessageBusSubscribeIntegration_ReflectionWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBus>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions), "Billing:"), "Billing:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQSubscriberOptions>>().Value;

        Assert.AreEqual("fanout", options.ExchangeType);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddRabbitMQMessageBusSubscribeIntegration_Reflection_AbstractImplementation_ThrowsArgumentException()
    {
        var services = new ServiceCollection();

        Assert.ThrowsExactly<ArgumentException>(() =>
            services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage, SubscriberServiceBus<TestMessage, RabbitMQSubscriberOptions>>(
                CreateConfiguration(nameof(RabbitMQSubscriberOptions))));
    }
}
