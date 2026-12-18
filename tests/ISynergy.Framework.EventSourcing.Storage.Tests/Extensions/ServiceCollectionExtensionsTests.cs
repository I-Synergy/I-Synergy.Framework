using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.EntityFramework;
using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.Configuration;
using ISynergy.Framework.EventSourcing.Storage.Extensions;
using ISynergy.Framework.EventSourcing.Storage.Services;
using ISynergy.Framework.EventSourcing.Storage.Tests.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EventSourcing.Storage.Tests.Extensions;

[TestClass]
[RequiresUnreferencedCode("These tests register the Entity Framework event store, which is reflection based and requires dynamic code.")]
[RequiresDynamicCode("These tests register the Entity Framework event store, which is reflection based and requires dynamic code.")]
public class ServiceCollectionExtensionsTests
{
    private static IConfiguration Configuration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value))
            .Build();

    private static ServiceCollection BaseServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<IEventArchiveStorage>());
        services.AddSingleton(Mock.Of<IEventTypeResolver>());
        services.AddSingleton(Mock.Of<IEventSerializer>());
        services.AddSingleton(Mock.Of<ITenantService>());
        services.AddSingleton(new EventSourcingDbContext(
            new DbContextOptionsBuilder<EventSourcingDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options,
            Mock.Of<ITenantService>()));
        return services;
    }

    [TestMethod]
    public void AddEventArchiving_RegisteredAggregateResolvesByFullNameAndShortName()
    {
        var factories = new Dictionary<string, Func<AggregateRoot<Guid>>>();
        DictionaryAggregateFactory.Register<Widget>(factories);

        var services = BaseServices();
        services.AddEventArchiving(Configuration(), factories);

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IAggregateFactory>();

        Assert.IsInstanceOfType<Widget>(factory.Create(nameof(Widget)));
        Assert.IsInstanceOfType<Widget>(factory.Create(typeof(Widget).FullName!));
    }

    [TestMethod]
    public void AddEventArchiving_WithFactories_RegistersDictionaryFactory_AndResolvesArchiver()
    {
        var services = BaseServices();
        services.AddEventArchiving(
            Configuration(),
            new Dictionary<string, Func<AggregateRoot<Guid>>> { [nameof(Widget)] = () => new Widget() });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var factory = provider.GetRequiredService<IAggregateFactory>();
        Assert.IsInstanceOfType<DictionaryAggregateFactory>(factory);
        Assert.IsInstanceOfType<Widget>(factory.Create(nameof(Widget)));
        Assert.IsInstanceOfType<EventArchiver>(scope.ServiceProvider.GetRequiredService<IEventArchiver>());
        Assert.IsInstanceOfType<EventArchiveReader>(scope.ServiceProvider.GetRequiredService<IEventArchiveReader>());
    }

    [TestMethod]
    public void AddEventArchiving_WithFactories_NullMap_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(
            () => new ServiceCollection().AddEventArchiving(Configuration(), null!));
    }

    [TestMethod]
    public void AddEventArchiving_BindsSettingsFromTheEventArchiveSection_AndKeepsDefaults()
    {
        var services = BaseServices();
        services.AddEventArchiving(
            Configuration(("EventArchive:RetentionDays", "30")),
            new Dictionary<string, Func<AggregateRoot<Guid>>>());

        using var provider = services.BuildServiceProvider();
        var settings = provider.GetRequiredService<IOptions<EventArchiveSettings>>().Value;

        Assert.AreEqual(30, settings.RetentionDays);
        Assert.AreEqual(100, settings.BatchSize);
    }
}
