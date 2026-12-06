using ISynergy.Framework.MessageBus.Abstractions;
using ISynergy.Framework.MessageBus.Extensions;
using ISynergy.Framework.MessageBus.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.MessageBus.Tests.Extensions;

/// <summary>
/// Tests for <see cref="ServiceCollectionExtensions"/>. In particular the topic-flavoured
/// registration helpers, which simply forward to the queue-flavoured ones.
/// </summary>
[TestClass]
public class ServiceCollectionExtensionsTests
{
    /// <summary>Minimal subscriber implementation used for the registration assertions.</summary>
    public sealed class TestSubscriber : ISubscriberServiceBus<TestMessage>
    {
        public Task SubscribeToMessageBusAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task UnSubscribeFromMessageBusAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> ProcessDataAsync(TestMessage queueMessage) => Task.FromResult(true);

        public bool ValidateMessage(TestMessage message) => message is not null;
    }

    /// <summary>Minimal publisher implementation used for the registration assertions.</summary>
    public sealed class TestPublisher : IPublisherServiceBus<TestMessage>
    {
        public Task SendMessageAsync(TestMessage queueMessage, Guid sessionId) => Task.CompletedTask;
    }

    [TestMethod]
    public void AddPublishingTopicMessageBus_RegistersPublisherAndImplementationAsSingleton()
    {
        var services = new ServiceCollection();

        var returned = services.AddPublishingTopicMessageBus<TestMessage, TestPublisher>();

        Assert.AreSame(services, returned, "The extension must return the same collection for chaining");
        Assert.Contains(
            d => d.ServiceType == typeof(TestPublisher),
            services,
            "The concrete implementation should be registered.");
        Assert.Contains(
            d => d.ServiceType == typeof(IPublisherServiceBus<TestMessage>),
            services,
            "The abstraction should be registered.");
        Assert.AreEqual(
            ServiceLifetime.Singleton,
            services.Single(d => d.ServiceType == typeof(TestPublisher)).Lifetime,
            "The registration should be a singleton.");
    }

    [TestMethod]
    public void AddPublishingTopicMessageBus_ResolvesAbstractionToImplementation()
    {
        var services = new ServiceCollection();
        services.AddPublishingTopicMessageBus<TestMessage, TestPublisher>();

        using var provider = services.BuildServiceProvider();
        var publisher = provider.GetRequiredService<IPublisherServiceBus<TestMessage>>();

        Assert.IsInstanceOfType<TestPublisher>(publisher);
        Assert.IsNotNull(provider.GetRequiredService<TestPublisher>());
    }

    [TestMethod]
    public void AddSubscribingQueueMessageBus_Singleton_RegistersImplementationOnceAndForwardsInterface()
    {
        var services = new ServiceCollection();
        services.AddSubscribingQueueMessageBus<TestMessage, TestSubscriber>();

        Assert.AreEqual(1, services.Count(d => d.ServiceType == typeof(TestSubscriber)));
        Assert.AreEqual(ServiceLifetime.Singleton, services.Single(d => d.ServiceType == typeof(TestSubscriber)).Lifetime);
        Assert.IsNotNull(services.Single(d => d.ServiceType == typeof(ISubscriberServiceBus<TestMessage>)).ImplementationFactory);
    }

    [TestMethod]
    public void AddSubscribingQueueMessageBus_Singleton_ResolvesConcreteAndInterfaceToSameInstance()
    {
        var services = new ServiceCollection();
        services.AddSubscribingQueueMessageBus<TestMessage, TestSubscriber>();
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var concrete = provider.GetRequiredService<TestSubscriber>();
        var abstraction = provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>();

        Assert.AreSame(concrete, abstraction, "The interface must resolve to the registered implementation.");
        Assert.AreSame(concrete, provider.GetRequiredService<TestSubscriber>());
    }

    [TestMethod]
    public void AddSubscribingQueueMessageBus_Scoped_ResolvesConcreteAndInterfaceToSameInstancePerScope()
    {
        var services = new ServiceCollection();
        services.AddSubscribingQueueMessageBus<TestMessage, TestSubscriber>(isScoped: true);
        using var provider = services.BuildServiceProvider(validateScopes: true);

        using var scope = provider.CreateScope();
        var concrete = scope.ServiceProvider.GetRequiredService<TestSubscriber>();
        var abstraction = scope.ServiceProvider.GetRequiredService<ISubscriberServiceBus<TestMessage>>();

        Assert.AreSame(concrete, abstraction, "The interface must resolve to the scoped implementation.");

        using var otherScope = provider.CreateScope();
        Assert.AreNotSame(abstraction, otherScope.ServiceProvider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
    }

    [TestMethod]
    public void AddSubscribingQueueMessageBus_FactorySingleton_ResolvesConcreteAndInterfaceToSameInstance()
    {
        var services = new ServiceCollection();
        services.AddSubscribingQueueMessageBus<TestMessage, TestSubscriber>(sp => new TestSubscriber());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var concrete = provider.GetRequiredService<TestSubscriber>();

        Assert.AreSame(concrete, provider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
    }

    [TestMethod]
    public void AddSubscribingQueueMessageBus_FactoryScoped_ResolvesConcreteAndInterfaceToSameInstancePerScope()
    {
        var services = new ServiceCollection();
        services.AddSubscribingQueueMessageBus<TestMessage, TestSubscriber>(sp => new TestSubscriber(), true);
        using var provider = services.BuildServiceProvider(validateScopes: true);

        using var scope = provider.CreateScope();
        var concrete = scope.ServiceProvider.GetRequiredService<TestSubscriber>();

        Assert.AreSame(concrete, scope.ServiceProvider.GetRequiredService<ISubscriberServiceBus<TestMessage>>());
    }

    [TestMethod]
    public void AddPublishingQueueMessageBus_Singleton_ResolvesConcreteAndInterfaceToSameInstance()
    {
        var services = new ServiceCollection();
        services.AddPublishingQueueMessageBus<TestMessage, TestPublisher>();
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var concrete = provider.GetRequiredService<TestPublisher>();

        Assert.AreSame(concrete, provider.GetRequiredService<IPublisherServiceBus<TestMessage>>());
    }
}
