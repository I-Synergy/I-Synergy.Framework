using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.Azure.Extensions;
using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using ISynergy.Framework.MessageBus.Azure.Tests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.MessageBus.Azure.Extensions;

/// <summary>
/// Tests the registration of the Azure Service Bus integration. The container is built and the subscriber is resolved,
/// which runs its constructor; the constructors only validate the options, so no Service Bus client is created and
/// nothing connects to Azure.
/// </summary>
[TestClass]
public class ServiceCollectionExtensionsTests
{
    private const string ConnectionString = "Endpoint=sb://fallback.servicebus.windows.net/;SharedAccessKeyName=key;SharedAccessKey=dmFsdWU=";

    private static IConfiguration CreateConfiguration(string section, string prefix = "") =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{prefix}{section}:ConnectionString"] = ConnectionString,
                [$"{prefix}{section}:QueueName"] = "orders",
                [$"{prefix}{section}:FullyQualifiedNamespace"] = "identity.servicebus.windows.net",
                [$"{prefix}{section}:ManagedIdentityClientId"] = "client-1"
            })
            .Build();

    private static IConfiguration CreateMinimalConfiguration(string section) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{section}:QueueName"] = "orders",
                [$"{section}:ConnectionString"] = ConnectionString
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
    public void AddAzureMessageBusPublishIntegration_JsonTypeInfo_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddAzureMessageBusPublishIntegration(
            CreateConfiguration(nameof(AzurePublisherOptions)), TestJsonContext.Default.TestMessage);

        Assert.AreSame(services, result);
    }

    [TestMethod]
    public void AddAzureMessageBusPublishIntegration_JsonTypeInfo_BindsAllPublisherOptions()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusPublishIntegration(
            CreateConfiguration(nameof(AzurePublisherOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzurePublisherOptions>>().Value;

        Assert.AreEqual(ConnectionString, options.ConnectionString);
        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual("identity.servicebus.windows.net", options.FullyQualifiedNamespace);
        Assert.AreEqual("client-1", options.ManagedIdentityClientId);
    }

    [TestMethod]
    public void AddAzureMessageBusPublishIntegration_JsonTypeInfoWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusPublishIntegration(
            CreateConfiguration(nameof(AzurePublisherOptions), "Orders:"), TestJsonContext.Default.TestMessage, "Orders:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzurePublisherOptions>>().Value;

        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual("identity.servicebus.windows.net", options.FullyQualifiedNamespace);
    }

    [TestMethod]
    public void AddAzureMessageBusPublishIntegration_JsonTypeInfoWithPrefix_IgnoresUnprefixedSection()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusPublishIntegration(
            CreateConfiguration(nameof(AzurePublisherOptions)), TestJsonContext.Default.TestMessage, "Orders:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzurePublisherOptions>>().Value;

        Assert.AreEqual(string.Empty, options.QueueName);
        Assert.IsNull(options.FullyQualifiedNamespace);
    }

    [TestMethod]
    public void AddAzureMessageBusPublishIntegration_OptionalKeysMissing_LeavesNamespaceAndIdentityNull()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusPublishIntegration(
            CreateMinimalConfiguration(nameof(AzurePublisherOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzurePublisherOptions>>().Value;

        Assert.AreEqual("orders", options.QueueName);
        Assert.IsNull(options.FullyQualifiedNamespace);
        Assert.IsNull(options.ManagedIdentityClientId);
    }

    [TestMethod]
    public void AddAzureMessageBusPublishIntegration_JsonTypeInfo_ResolvesOneSingletonPublisherForBothServiceTypes()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusPublishIntegration(
            CreateConfiguration(nameof(AzurePublisherOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var first = provider.GetRequiredService<IPublisherServiceBus<TestMessage>>();
        var second = provider.GetRequiredService<IPublisherServiceBus<TestMessage>>();

        Assert.AreSame(first, second);
        Assert.AreEqual(
            ServiceLifetime.Singleton,
            services.Single(d => d.ServiceType == typeof(IPublisherServiceBus<TestMessage>)).Lifetime);
    }

    [TestMethod]
    public void AddAzureMessageBusPublishIntegration_JsonTypeInfoWithoutAuthentication_ThrowsWhenResolved()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [$"{nameof(AzurePublisherOptions)}:QueueName"] = "orders" })
            .Build();
        services.AddAzureMessageBusPublishIntegration(configuration, TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => provider.GetRequiredService<IPublisherServiceBus<TestMessage>>());
    }

    [TestMethod]
    public void AddAzureMessageBusPublishIntegration_CalledTwice_KeepsOnePublisherRegistration()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(nameof(AzurePublisherOptions));

        services.AddAzureMessageBusPublishIntegration(configuration, TestJsonContext.Default.TestMessage);
        services.AddAzureMessageBusPublishIntegration(configuration, TestJsonContext.Default.TestMessage);

        Assert.AreEqual(1, services.Count(d => d.ServiceType == typeof(IPublisherServiceBus<TestMessage>)));
    }

    // ------------------------------------------------------------------ //
    // Publish integration, reflection-based
    // ------------------------------------------------------------------ //

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddAzureMessageBusPublishIntegration_Reflection_BindsOptionsAndResolvesSingletonPublisher()
    {
        var services = new ServiceCollection();
        var result = services.AddAzureMessageBusPublishIntegration<TestMessage>(CreateConfiguration(nameof(AzurePublisherOptions)));
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzurePublisherOptions>>().Value;
        var publisher = provider.GetRequiredService<IPublisherServiceBus<TestMessage>>();

        Assert.AreSame(services, result);
        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual("client-1", options.ManagedIdentityClientId);
        Assert.AreSame(publisher, provider.GetRequiredService<IPublisherServiceBus<TestMessage>>());
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddAzureMessageBusPublishIntegration_ReflectionWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusPublishIntegration<TestMessage>(
            CreateConfiguration(nameof(AzurePublisherOptions), "Billing:"), "Billing:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzurePublisherOptions>>().Value;

        Assert.AreEqual(ConnectionString, options.ConnectionString);
    }

    // ------------------------------------------------------------------ //
    // Subscribe integration, AOT-safe (JsonTypeInfo)
    // ------------------------------------------------------------------ //

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfo_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(AzureSubscriberOptions)), TestJsonContext.Default.TestMessage);

        Assert.AreSame(services, result);
    }

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfo_BindsAllSubscriberOptions()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(AzureSubscriberOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzureSubscriberOptions>>().Value;

        Assert.AreEqual(ConnectionString, options.ConnectionString);
        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual("identity.servicebus.windows.net", options.FullyQualifiedNamespace);
        Assert.AreEqual("client-1", options.ManagedIdentityClientId);
    }

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfoWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(AzureSubscriberOptions), "Orders:"), TestJsonContext.Default.TestMessage, "Orders:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzureSubscriberOptions>>().Value;

        Assert.AreEqual("orders", options.QueueName);
    }

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfo_ResolvesSubscriberAsConcreteImplementation()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(AzureSubscriberOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var subscriber = provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>();

        Assert.IsInstanceOfType<TestSubscriberServiceBusAot>(subscriber);
        Assert.AreSame(subscriber, provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
    }

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfo_RegistersSubscriberAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(AzureSubscriberOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var descriptor = services.Single(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>));
        var implementation = services.Single(d => d.ServiceType == typeof(TestSubscriberServiceBusAot));

        Assert.AreEqual(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.AreEqual(ServiceLifetime.Singleton, implementation.Lifetime);
        Assert.IsNotNull(descriptor.ImplementationFactory, "The interface forwards to the registered implementation.");
        Assert.AreSame(
            provider.GetRequiredService<TestSubscriberServiceBusAot>(),
            provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
        Assert.AreSame(
            provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>(),
            provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
    }

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfo_ResolvesConcreteAndInterfaceToSameSingleton()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(AzureSubscriberOptions)), TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        var concrete = provider.GetRequiredService<TestSubscriberServiceBusAot>();

        Assert.AreSame(concrete, provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
        Assert.AreSame(concrete, provider.GetRequiredService<TestSubscriberServiceBusAot>());
    }

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfo_RegistersJsonTypeInfoAsSingleton()
    {
        var services = new ServiceCollection();
        var jsonTypeInfo = TestJsonContext.Default.TestMessage;
        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(
            CreateConfiguration(nameof(AzureSubscriberOptions)), jsonTypeInfo);
        using var provider = BuildProvider(services);

        var descriptor = services.Single(d => d.ServiceType == typeof(JsonTypeInfo<TestMessage>));

        Assert.AreEqual(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.AreSame(jsonTypeInfo, provider.GetRequiredService<JsonTypeInfo<TestMessage>>());
    }

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfo_CalledTwice_KeepsOneSubscriberRegistration()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(nameof(AzureSubscriberOptions));

        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(configuration, TestJsonContext.Default.TestMessage);
        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(configuration, TestJsonContext.Default.TestMessage);

        Assert.AreEqual(1, services.Count(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>)));
        Assert.AreEqual(1, services.Count(d => d.ServiceType == typeof(JsonTypeInfo<TestMessage>)));
    }

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfoWithoutAuthentication_ThrowsWhenResolved()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [$"{nameof(AzureSubscriberOptions)}:QueueName"] = "orders" })
            .Build();
        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBusAot>(configuration, TestJsonContext.Default.TestMessage);
        using var provider = BuildProvider(services);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
    }

    [TestMethod]
    public void AddAzureMessageBusSubscribeIntegration_JsonTypeInfo_AbstractImplementation_ThrowsArgumentException()
    {
        var services = new ServiceCollection();

        Assert.ThrowsExactly<ArgumentException>(() =>
            services.AddAzureMessageBusSubscribeIntegration<TestMessage, SubscriberServiceBus<TestMessage, AzureSubscriberOptions>>(
                CreateConfiguration(nameof(AzureSubscriberOptions)), TestJsonContext.Default.TestMessage));
    }

    // ------------------------------------------------------------------ //
    // Subscribe integration, reflection-based
    // ------------------------------------------------------------------ //

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddAzureMessageBusSubscribeIntegration_Reflection_ResolvesSubscriberAndBindsOptions()
    {
        var services = new ServiceCollection();
        var result = services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBus>(
            CreateConfiguration(nameof(AzureSubscriberOptions)));
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzureSubscriberOptions>>().Value;
        var subscriber = provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>();

        Assert.AreSame(services, result);
        Assert.IsInstanceOfType<TestSubscriberServiceBus>(subscriber);
        Assert.AreEqual("orders", options.QueueName);
        Assert.AreEqual("identity.servicebus.windows.net", options.FullyQualifiedNamespace);
        Assert.AreEqual(
            ServiceLifetime.Singleton,
            services.Single(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>)).Lifetime);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddAzureMessageBusSubscribeIntegration_ReflectionWithPrefix_BindsFromPrefixedSection()
    {
        var services = new ServiceCollection();
        services.AddAzureMessageBusSubscribeIntegration<TestMessage, TestSubscriberServiceBus>(
            CreateConfiguration(nameof(AzureSubscriberOptions), "Billing:"), "Billing:");
        using var provider = BuildProvider(services);

        var options = provider.GetRequiredService<IOptions<AzureSubscriberOptions>>().Value;

        Assert.AreEqual("client-1", options.ManagedIdentityClientId);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based overload of the message bus registration.")]
    [RequiresDynamicCode("Calls the reflection-based overload of the message bus registration.")]
    public void AddAzureMessageBusSubscribeIntegration_Reflection_AbstractImplementation_ThrowsArgumentException()
    {
        var services = new ServiceCollection();

        Assert.ThrowsExactly<ArgumentException>(() =>
            services.AddAzureMessageBusSubscribeIntegration<TestMessage, SubscriberServiceBus<TestMessage, AzureSubscriberOptions>>(
                CreateConfiguration(nameof(AzureSubscriberOptions))));
    }
}
