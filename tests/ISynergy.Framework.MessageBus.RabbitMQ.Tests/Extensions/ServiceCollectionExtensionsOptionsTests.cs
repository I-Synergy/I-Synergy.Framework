using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.RabbitMQ.Extensions;
using ISynergy.Framework.MessageBus.RabbitMQ.Options.Queue;
using ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Extensions;

/// <summary>
/// Tests how the RabbitMQ integration binds its options and wires the publisher. Only the container is built; no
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
                [$"{prefix}{section}:ExchangeType"] = "fanout"
            })
            .Build();

    private static ServiceProvider BuildProvider(IServiceCollection services)
    {
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        // The subscribe integrations register the abstract SubscriberServiceBus<,> as its own implementation, which the
        // container refuses to build. Leave those descriptors out so the options and publisher can still be resolved.
        foreach (var descriptor in services.Where(d => d.ImplementationType is { IsAbstract: true }).ToList())
            services.Remove(descriptor);

        return services.BuildServiceProvider(validateScopes: true);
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

#pragma warning disable IL2026, IL3050 // Reflection-based overloads are exercised on purpose; AOT is not a test concern.

    // ------------------------------------------------------------------ //
    // Publish integration, reflection-based
    // ------------------------------------------------------------------ //

    [TestMethod]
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
    public void AddRabbitMQMessageBusPublishIntegration_ReflectionWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusPublishIntegration<TestMessage>(
            CreateConfiguration(nameof(RabbitMQPublisherOptions), "Billing:"), "Billing:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQPublisherOptions>>().Value;

        Assert.AreEqual("amqp://guest:guest@broker:5672", options.ConnectionString);
    }

#pragma warning restore IL2026, IL3050

    // ------------------------------------------------------------------ //
    // Subscribe integration
    // ------------------------------------------------------------------ //

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_BindsAllSubscriberOptions()
    {
        var services = new ServiceCollection();
        var result = services.AddRabbitMQMessageBusSubscribeIntegration(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQSubscriberOptions>>().Value;

        Assert.AreSame(services, result);
        Assert.AreEqual("amqp://guest:guest@broker:5672", options.ConnectionString);
        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual("orders-exchange", options.ExchangeName);
        Assert.AreEqual("fanout", options.ExchangeType);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfoWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions), "Orders:"), TestJsonContext.Default.TestMessage, "Orders:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQSubscriberOptions>>().Value;

        Assert.AreEqual("orders", options.QueueName);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_JsonTypeInfo_RegistersSubscriberAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions)), TestJsonContext.Default.TestMessage);

        var descriptor = services.Single(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>));

        Assert.AreEqual(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_ExchangeKeysMissing_KeepsDefaultExchange()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{nameof(RabbitMQSubscriberOptions)}:QueueName"] = "orders"
            })
            .Build();
        services.AddRabbitMQMessageBusSubscribeIntegration(configuration, TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQSubscriberOptions>>().Value;

        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual(string.Empty, options.ExchangeName);
        Assert.AreEqual(global::RabbitMQ.Client.ExchangeType.Direct, options.ExchangeType);
    }

#pragma warning disable IL2026, IL3050

    [TestMethod]
    public void AddRabbitMQMessageBusSubscribeIntegration_ReflectionWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddRabbitMQMessageBusSubscribeIntegration<TestMessage>(
            CreateConfiguration(nameof(RabbitMQSubscriberOptions), "Billing:"), "Billing:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<RabbitMQSubscriberOptions>>().Value;

        Assert.AreEqual("fanout", options.ExchangeType);
    }

#pragma warning restore IL2026, IL3050
}
