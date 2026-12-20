using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.MasterData;

/// <summary>The service that combines the fixed lists with the dynamic collections an application registered.</summary>
[TestClass]
public sealed class MasterDataServiceTests
{
    /// <summary>Gets or sets the context of the running test.</summary>
    public TestContext TestContext { get; set; } = null!;

    private sealed record Unit(string Code);

    private sealed record Vat(Guid Id, int Percentage);

    private sealed class ListProvider<TItem>(Func<IReadOnlyList<TItem>> load) : IMasterDataProvider<TItem>
        where TItem : class
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<TItem>> LoadAsync(CancellationToken cancellationToken = default)
        {
            Calls++;

            return Task.FromResult(load());
        }
    }

    private static readonly Guid HighId = Guid.NewGuid();

    private static (MasterDataService Service, ListProvider<Unit> Units, ListProvider<Vat> Vats) Create(bool failVat = false)
    {
        var units = new ListProvider<Unit>(() => [new Unit("pcs"), new Unit("kg")]);
        var vats = new ListProvider<Vat>(() => failVat ? throw new IOException("vat store down") : [new Vat(HighId, 21)]);
        var service = new MasterDataService(
        [
            new MasterDataCollection<Unit, string>(units, u => u.Code, null, null, TimeProvider.System),
            new MasterDataCollection<Vat, Guid>(vats, v => v.Id, null, null, TimeProvider.System),
        ]);

        return (service, units, vats);
    }

    [TestMethod]
    public void Constructor_RefusesNull()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new MasterDataService(null!));
    }

    [TestMethod]
    public async Task TheDefaultService_HasTheFixedListsAndNoDynamicCollections()
    {
        var service = MasterDataService.Default;

        Assert.IsTrue(service.Countries.IsValidCountryCode("NL"));
        Assert.IsTrue(service.Currencies.IsValidCurrencyCode("EUR"));
        Assert.IsTrue(service.Continents.TryGetByCode("EUR", out _));
        Assert.IsTrue(service.Cultures.IsValidCultureCode("nl-NL"));
        Assert.ThrowsExactly<InvalidOperationException>(() => service.GetCollection<Unit, string>());

        await service.LoadAsync(TestContext.CancellationToken);
        await service.EnsureLoadedAsync(TestContext.CancellationToken);
        service.Clear();
    }

    [TestMethod]
    public void EveryService_SharesTheSameFixedLists()
    {
        var other = new MasterDataService([]);

        Assert.AreSame(MasterDataService.Default.Countries, other.Countries);
        Assert.AreSame(MasterDataService.Default.Currencies, other.Currencies);
        Assert.AreSame(MasterDataService.Default.Continents, other.Continents);
        Assert.AreSame(MasterDataService.Default.Cultures, other.Cultures);
    }

    [TestMethod]
    public void GetCollection_FindsTheCollectionByItemAndKeyType()
    {
        var (service, _, _) = Create();

        Assert.AreEqual("pcs", Load(service.GetCollection<Unit, string>()).All[0].Code);
        Assert.AreEqual(21, Load(service.GetCollection<Vat, Guid>()).All[0].Percentage);
        Assert.ThrowsExactly<InvalidOperationException>(() => service.GetCollection<Unit, Guid>());
        Assert.ThrowsExactly<InvalidOperationException>(() => service.GetCollection<Vat, string>());
    }

    [TestMethod]
    public async Task LoadAsync_LoadsEveryCollection_AndClearDiscardsThem()
    {
        var (service, units, vats) = Create();

        await service.LoadAsync(TestContext.CancellationToken);

        Assert.IsTrue(service.GetCollection<Unit, string>().IsLoaded);
        Assert.IsTrue(service.GetCollection<Vat, Guid>().TryGetByKey(HighId, out var vat));
        Assert.AreEqual(21, vat.Percentage);

        service.Clear();

        Assert.IsFalse(service.GetCollection<Unit, string>().IsLoaded);
        Assert.IsFalse(service.GetCollection<Vat, Guid>().IsLoaded);
        Assert.AreEqual(1, units.Calls);
        Assert.AreEqual(1, vats.Calls);
    }

    [TestMethod]
    public async Task EnsureLoadedAsync_LoadsOnlyWhatIsMissing()
    {
        var (service, units, vats) = Create();

        await service.GetCollection<Unit, string>().LoadAsync(TestContext.CancellationToken);
        await service.EnsureLoadedAsync(TestContext.CancellationToken);

        Assert.AreEqual(1, units.Calls, "already loaded");
        Assert.AreEqual(1, vats.Calls, "was missing");
    }

    [TestMethod]
    public async Task WhenOneCollectionFails_TheOthersStillLoad_AndTheErrorIsRethrown()
    {
        var (service, _, _) = Create(failVat: true);

        await Assert.ThrowsExactlyAsync<IOException>(() => service.LoadAsync(TestContext.CancellationToken));

        Assert.IsTrue(service.GetCollection<Unit, string>().IsLoaded);
        Assert.IsFalse(service.GetCollection<Vat, Guid>().IsLoaded);
    }

    private static IMasterDataCollection<TItem, TKey> Load<TItem, TKey>(IMasterDataCollection<TItem, TKey> collection)
        where TItem : class
        where TKey : notnull
    {
        collection.LoadAsync().GetAwaiter().GetResult();

        return collection;
    }
}
