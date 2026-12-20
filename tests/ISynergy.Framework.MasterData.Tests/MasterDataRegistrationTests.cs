using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Extensions;
using ISynergy.Framework.MasterData.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.MasterData;

/// <summary>Registration of the service and of the application's dynamic collections.</summary>
[TestClass]
public sealed class MasterDataRegistrationTests
{
    /// <summary>Gets or sets the context of the running test.</summary>
    public TestContext TestContext { get; set; } = null!;

    private sealed record VatCode(Guid Id, string Name, int Percentage);

    private sealed record Salutation(string Code, string Text);

    private sealed class Store
    {
        public int Reads { get; set; }
    }

    private static readonly Guid HighId = Guid.NewGuid();

    private sealed class VatCodeProvider(Store store) : IMasterDataProvider<VatCode>
    {
        public Task<IReadOnlyList<VatCode>> LoadAsync(CancellationToken cancellationToken = default)
        {
            store.Reads++;

            return Task.FromResult<IReadOnlyList<VatCode>>([new VatCode(HighId, "High rate", 21), new VatCode(Guid.NewGuid(), "Low rate", 9)]);
        }
    }

    private sealed class OtherVatCodeProvider : IMasterDataProvider<VatCode>
    {
        public Task<IReadOnlyList<VatCode>> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VatCode>>([]);
    }

    private sealed class SalutationProvider : IMasterDataProvider<Salutation>
    {
        public Task<IReadOnlyList<Salutation>> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Salutation>>([new Salutation("mr", "Dear Sir")]);
    }

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static ServiceProvider Build(Action<ServiceCollection>? arrange = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<Store>();
        arrange?.Invoke(services);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    [TestMethod]
    public void AddMasterData_RefusesNull()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ServiceCollectionExtensions.AddMasterData(null!, _ => { }));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ServiceCollection().AddMasterData(null!));
    }

    [TestMethod]
    public async Task ARegisteredCollection_IsBuiltByDependencyInjection_AndLoadedByTheService()
    {
        await using var provider = Build(services => services.AddMasterData(builder => builder
            .AddCollection<VatCode, Guid, VatCodeProvider>(v => v.Id, searchTexts: v => [v.Name])
            .AddCollection<Salutation, string, SalutationProvider>(s => s.Code)));
        var service = provider.GetRequiredService<IMasterDataService>();

        await service.LoadAsync(TestContext.CancellationToken);

        var vat = service.GetCollection<VatCode, Guid>();
        Assert.IsTrue(vat.TryGetByKey(HighId, out var high));
        Assert.AreEqual(21, high.Percentage);
        Assert.HasCount(1, vat.Search("high"));
        Assert.AreEqual(1, provider.GetRequiredService<Store>().Reads, "the provider got its dependency from DI");
        Assert.AreSame(vat, provider.GetRequiredService<IMasterDataCollection<VatCode, Guid>>());
        Assert.IsTrue(service.GetCollection<Salutation, string>().IsValidKey("MR"));
        Assert.IsFalse(service.GetCollection<Salutation, string>().IsSearchable);
    }

    [TestMethod]
    public void TheBuilder_ExposesTheServices_AndRefusesBadArguments()
    {
        var services = new ServiceCollection();
        services.AddMasterData(builder =>
        {
            Assert.AreSame(services, builder.Services);
            Assert.ThrowsExactly<ArgumentNullException>(() => builder.AddCollection<VatCode, Guid, VatCodeProvider>(null!));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddCollection<VatCode, Guid, VatCodeProvider>(v => v.Id, TimeSpan.Zero));
        });
    }

    [TestMethod]
    public async Task RegisteringTheSameCollectionTwice_KeepsTheFirst()
    {
        await using var provider = Build(services =>
        {
            services.AddMasterData(builder => builder.AddCollection<VatCode, Guid, VatCodeProvider>(v => v.Id));
            services.AddMasterData(builder => builder.AddCollection<VatCode, Guid, OtherVatCodeProvider>(v => v.Id));
        });
        var service = provider.GetRequiredService<IMasterDataService>();

        await service.LoadAsync(TestContext.CancellationToken);

        Assert.HasCount(2, service.GetCollection<VatCode, Guid>().All, "the first provider is the one in use");
        Assert.HasCount(1, provider.GetServices<IMasterDataCollection>());
        Assert.AreEqual(1, provider.GetRequiredService<Store>().Reads);
    }

    [TestMethod]
    public async Task TheCollection_UsesTheTimeProviderOfTheContainer_AndTheSystemClockWithout()
    {
        var now = new DateTimeOffset(2001, 1, 1, 9, 0, 0, TimeSpan.Zero);
        await using var withClock = Build(services =>
        {
            services.AddSingleton<TimeProvider>(new ManualTimeProvider(now));
            services.AddMasterData(builder => builder.AddCollection<VatCode, Guid, VatCodeProvider>(v => v.Id, TimeSpan.FromHours(1)));
        });
        await using var withoutClock = Build(services =>
            services.AddMasterData(builder => builder.AddCollection<VatCode, Guid, VatCodeProvider>(v => v.Id)));

        var pinned = withClock.GetRequiredService<IMasterDataCollection<VatCode, Guid>>();
        var system = withoutClock.GetRequiredService<IMasterDataCollection<VatCode, Guid>>();
        await pinned.LoadAsync(TestContext.CancellationToken);
        await system.LoadAsync(TestContext.CancellationToken);

        Assert.AreEqual(now, pinned.LoadedAt);
        Assert.IsTrue(system.LoadedAt > now);
    }

    [TestMethod]
    public async Task AServiceRegisteredFirst_IsKept_ButItsCollectionsAreStillRegistered()
    {
        await using var provider = Build(services =>
        {
            services.AddSingleton<IMasterDataService>(MasterDataService.Default);
            services.AddMasterData(builder => builder.AddCollection<VatCode, Guid, VatCodeProvider>(v => v.Id));
        });

        Assert.AreSame(MasterDataService.Default, provider.GetRequiredService<IMasterDataService>());
        Assert.HasCount(1, provider.GetServices<IMasterDataCollection>());
        await Task.CompletedTask;
    }

    [TestMethod]
    public void WithoutCollections_TheServiceHasOnlyTheFixedLists()
    {
        using var provider = Build(services => services.AddMasterData());
        var service = provider.GetRequiredService<IMasterDataService>();

        Assert.IsTrue(service.Countries.IsValidCountryCode("NL"));
        Assert.ThrowsExactly<InvalidOperationException>(() => service.GetCollection<VatCode, Guid>());
        Assert.AreSame(service, provider.GetRequiredService<IMasterDataService>(), "a singleton");
    }
}
