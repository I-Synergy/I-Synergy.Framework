using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.MasterData;

/// <summary>The dynamic collection: snapshots, loading, failure, expiry, concurrency and search.</summary>
[TestClass]
public sealed class MasterDataCollectionTests
{
    /// <summary>Gets or sets the context of the running test.</summary>
    public TestContext TestContext { get; set; } = null!;

    private static readonly string[] MrOnly = ["mr"];

    private sealed record Title(string Code, string Name);

    private sealed record Vat(Guid Id, string Code, int Percentage);

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class ScriptedProvider<TItem>(params Func<CancellationToken, Task<IReadOnlyList<TItem>?>>[] steps) : IMasterDataProvider<TItem>
        where TItem : class
    {
        private int _calls;

        public int Calls => _calls;

        public async Task<IReadOnlyList<TItem>> LoadAsync(CancellationToken cancellationToken = default)
        {
            var step = steps[Math.Min(Interlocked.Increment(ref _calls) - 1, steps.Length - 1)];

            return (await step(cancellationToken))!;
        }
    }

    private static Func<CancellationToken, Task<IReadOnlyList<TItem>?>> Returns<TItem>(params TItem[] items) =>
        _ => Task.FromResult<IReadOnlyList<TItem>?>(items);

    private static readonly DateTimeOffset Start = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    private static MasterDataCollection<Title, string> Titles(
        IMasterDataProvider<Title> provider,
        TimeSpan? expiry = null,
        bool searchable = false,
        TimeProvider? time = null) =>
        new(provider, t => t.Code, expiry, searchable ? t => [t.Name] : null, time ?? new ManualTimeProvider(Start));

    private static readonly Title Mr = new("mr", "Mister");

    private static readonly Title Mrs = new("mrs", "Misses");

    [TestMethod]
    public void Constructor_RefusesMissingArgumentsAndANonPositiveExpiry()
    {
        var provider = new ScriptedProvider<Title>(Returns(Mr));

        Assert.ThrowsExactly<ArgumentNullException>(() => new MasterDataCollection<Title, string>(null!, t => t.Code, null, null, TimeProvider.System));
        Assert.ThrowsExactly<ArgumentNullException>(() => new MasterDataCollection<Title, string>(provider, null!, null, null, TimeProvider.System));
        Assert.ThrowsExactly<ArgumentNullException>(() => new MasterDataCollection<Title, string>(provider, t => t.Code, null, null, null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Titles(provider, TimeSpan.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Titles(provider, TimeSpan.FromSeconds(-1)));
    }

    [TestMethod]
    public void BeforeTheFirstLoad_TheCollectionIsNotLoadedAndReadsThrow()
    {
        var collection = Titles(new ScriptedProvider<Title>(Returns(Mr)), TimeSpan.FromHours(1), searchable: true);

        Assert.IsFalse(collection.IsLoaded);
        Assert.IsNull(collection.LoadedAt);
        Assert.IsFalse(collection.IsExpired);
        Assert.ThrowsExactly<InvalidOperationException>(() => collection.All);
        Assert.ThrowsExactly<InvalidOperationException>(() => collection.TryGetByKey("mr", out _));
        Assert.ThrowsExactly<InvalidOperationException>(() => collection.IsValidKey("mr"));
        Assert.ThrowsExactly<InvalidOperationException>(() => collection.Search("mister"));
    }

    [TestMethod]
    public async Task LoadAsync_FillsTheSnapshot_AndStringKeysIgnoreCase()
    {
        var time = new ManualTimeProvider(Start);
        var collection = Titles(new ScriptedProvider<Title>(Returns(Mr, Mrs)), time: time);

        await collection.LoadAsync(TestContext.CancellationToken);

        Assert.IsTrue(collection.IsLoaded);
        Assert.AreEqual(Start, collection.LoadedAt);
        Assert.HasCount(2, collection.All);
        Assert.IsTrue(collection.TryGetByKey("MR", out var found));
        Assert.AreSame(Mr, found);
        Assert.IsFalse(collection.TryGetByKey("dr", out var missing));
        Assert.IsNull(missing);
        Assert.IsTrue(collection.IsValidKey("Mrs"));
        Assert.IsFalse(collection.IsValidKey("dr"));
    }

    [TestMethod]
    public async Task GuidKeys_AreFoundByTheirDefaultEquality()
    {
        var id = Guid.NewGuid();
        var vat = new Vat(id, "high", 21);
        var collection = new MasterDataCollection<Vat, Guid>(
            new ScriptedProvider<Vat>(Returns(vat)), v => v.Id, null, null, TimeProvider.System);

        await collection.LoadAsync(TestContext.CancellationToken);

        Assert.IsTrue(collection.TryGetByKey(id, out var found));
        Assert.AreEqual(21, found.Percentage);
        Assert.IsFalse(collection.IsValidKey(Guid.NewGuid()));
    }

    [TestMethod]
    public async Task LoadAsync_ReplacesThePreviousSnapshot()
    {
        var collection = Titles(new ScriptedProvider<Title>(Returns(Mr), Returns(Mrs)));

        await collection.LoadAsync(TestContext.CancellationToken);
        var first = collection.All;
        await collection.LoadAsync(TestContext.CancellationToken);

        Assert.HasCount(1, first);
        Assert.AreEqual("mr", first[0].Code, "a snapshot that was handed out does not change");
        Assert.AreEqual("mrs", collection.All.Single().Code);
        Assert.IsFalse(collection.IsValidKey("mr"));
    }

    [TestMethod]
    public async Task LoadAsync_RefusesNoListAndDuplicateKeys_AndStaysNotLoaded()
    {
        var noList = Titles(new ScriptedProvider<Title>(_ => Task.FromResult<IReadOnlyList<Title>?>(null)));
        var duplicates = Titles(new ScriptedProvider<Title>(Returns(Mr, new Title("MR", "Again"))));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => noList.LoadAsync(TestContext.CancellationToken));
        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => duplicates.LoadAsync(TestContext.CancellationToken));

        Assert.Contains("MR", error.Message);
        Assert.IsFalse(noList.IsLoaded);
        Assert.IsFalse(duplicates.IsLoaded);
    }

    [TestMethod]
    public async Task AFailedReload_KeepsThePreviousSnapshot_AndRethrows()
    {
        var collection = Titles(new ScriptedProvider<Title>(Returns(Mr), _ => throw new IOException("down"), Returns(Mrs)));

        await collection.LoadAsync(TestContext.CancellationToken);
        await Assert.ThrowsExactlyAsync<IOException>(() => collection.LoadAsync(TestContext.CancellationToken));

        Assert.IsTrue(collection.IsLoaded);
        Assert.AreEqual("mr", collection.All.Single().Code);

        await collection.LoadAsync(TestContext.CancellationToken);
        Assert.AreEqual("mrs", collection.All.Single().Code, "the next load works again");
    }

    [TestMethod]
    public async Task Clear_DiscardsTheSnapshot()
    {
        var collection = Titles(new ScriptedProvider<Title>(Returns(Mr)));

        await collection.LoadAsync(TestContext.CancellationToken);
        collection.Clear();

        Assert.IsFalse(collection.IsLoaded);
        Assert.ThrowsExactly<InvalidOperationException>(() => collection.All);

        await collection.LoadAsync(TestContext.CancellationToken);
        Assert.IsTrue(collection.IsLoaded);
    }

    [TestMethod]
    public async Task Expiry_MarksTheSnapshotExpired_ButStillServesIt()
    {
        var time = new ManualTimeProvider(Start);
        var collection = Titles(new ScriptedProvider<Title>(Returns(Mr)), TimeSpan.FromMinutes(10), time: time);

        await collection.LoadAsync(TestContext.CancellationToken);
        time.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromTicks(1));
        Assert.IsFalse(collection.IsExpired);

        time.Advance(TimeSpan.FromTicks(1));
        Assert.IsTrue(collection.IsExpired);
        Assert.HasCount(1, collection.All, "an expired snapshot is still served");
    }

    [TestMethod]
    public async Task WithoutAnExpiry_ASnapshotNeverExpires()
    {
        var time = new ManualTimeProvider(Start);
        var collection = Titles(new ScriptedProvider<Title>(Returns(Mr)), time: time);

        await collection.LoadAsync(TestContext.CancellationToken);
        time.Advance(TimeSpan.FromDays(3650));

        Assert.IsFalse(collection.IsExpired);
    }

    [TestMethod]
    public async Task EnsureLoadedAsync_LoadsWhenMissingOrExpired_AndOtherwiseDoesNothing()
    {
        var time = new ManualTimeProvider(Start);
        var provider = new ScriptedProvider<Title>(Returns(Mr));
        var collection = Titles(provider, TimeSpan.FromMinutes(10), time: time);

        await collection.EnsureLoadedAsync(TestContext.CancellationToken);
        Assert.AreEqual(1, provider.Calls, "not loaded: loads");

        await collection.EnsureLoadedAsync(TestContext.CancellationToken);
        Assert.AreEqual(1, provider.Calls, "fresh: does nothing");

        time.Advance(TimeSpan.FromMinutes(11));
        await collection.EnsureLoadedAsync(TestContext.CancellationToken);
        Assert.AreEqual(2, provider.Calls, "expired: loads");
        Assert.IsFalse(collection.IsExpired);
    }

    [TestMethod]
    public async Task ConcurrentLoads_ShareOneLoad()
    {
        var release = new TaskCompletionSource<IReadOnlyList<Title>?>();
        var provider = new ScriptedProvider<Title>(_ => release.Task);
        var collection = Titles(provider);

        var loads = Enumerable.Range(0, 5).Select(_ => collection.LoadAsync(TestContext.CancellationToken)).ToArray();
        release.SetResult([Mr]);
        await Task.WhenAll(loads);

        Assert.AreEqual(1, provider.Calls);
        Assert.HasCount(1, collection.All);
    }

    [TestMethod]
    public async Task WhenTheSharedLoadFails_TheWaitingCallLoadsItself()
    {
        var release = new TaskCompletionSource<IReadOnlyList<Title>?>();
        var provider = new ScriptedProvider<Title>(_ => release.Task, Returns(Mr));
        var collection = Titles(provider);

        var first = collection.LoadAsync(TestContext.CancellationToken);
        var second = collection.LoadAsync(TestContext.CancellationToken);
        release.SetException(new IOException("down"));

        await Assert.ThrowsExactlyAsync<IOException>(() => first);
        await second;

        Assert.AreEqual(2, provider.Calls);
        Assert.IsTrue(collection.IsLoaded);
    }

    [TestMethod]
    public async Task ACancelledToken_CancelsTheCall_AndNotTheCollection()
    {
        var collection = Titles(new ScriptedProvider<Title>(Returns(Mr)));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => collection.LoadAsync(cancelled.Token));
        Assert.IsFalse(collection.IsLoaded);

        await collection.LoadAsync(TestContext.CancellationToken);
        Assert.IsTrue(collection.IsLoaded);
    }

    [TestMethod]
    public async Task Search_FindsByTheRegisteredTexts_AndRefusesACollectionWithoutThem()
    {
        var provider = new ScriptedProvider<Title>(Returns(Mr, Mrs, new Title("none", string.Empty)));
        var searchable = new MasterDataCollection<Title, string>(provider, t => t.Code, null, t => t.Name.Length == 0 ? [] : [t.Name], TimeProvider.System);
        var plain = Titles(new ScriptedProvider<Title>(Returns(Mr)));

        await searchable.LoadAsync(TestContext.CancellationToken);
        await plain.LoadAsync(TestContext.CancellationToken);

        Assert.IsTrue(searchable.IsSearchable);
        Assert.IsFalse(plain.IsSearchable);
        Assert.AreSequenceEqual(MrOnly, searchable.Search("MISTER").Select(t => t.Code).ToArray());
        Assert.HasCount(2, searchable.Search("mis"));
        Assert.IsEmpty(searchable.Search(" "));
        Assert.ThrowsExactly<NotSupportedException>(() => plain.Search("mister"));
    }

    [TestMethod]
    public async Task LoadAsync_RefusesANullItemAndANullKey_WithAnExplainingError()
    {
        var nullItem = Titles(new ScriptedProvider<Title>(_ => Task.FromResult<IReadOnlyList<Title>?>([Mr, null!])));
        var nullKey = Titles(new ScriptedProvider<Title>(Returns(new Title(null!, "No code"))));

        var itemError = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => nullItem.LoadAsync(TestContext.CancellationToken));
        var keyError = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => nullKey.LoadAsync(TestContext.CancellationToken));

        Assert.Contains("null item", itemError.Message);
        Assert.Contains("key", keyError.Message);
        Assert.IsFalse(nullItem.IsLoaded);
        Assert.IsFalse(nullKey.IsLoaded);
    }

    [TestMethod]
    public async Task ACancelledReload_KeepsThePreviousSnapshot()
    {
        using var source = new CancellationTokenSource();
        var collection = Titles(new ScriptedProvider<Title>(
            Returns(Mr),
            async token =>
            {
                await source.CancelAsync();
                token.ThrowIfCancellationRequested();

                return [Mrs];
            }));

        await collection.LoadAsync(TestContext.CancellationToken);
        await Assert.ThrowsAsync<OperationCanceledException>(() => collection.LoadAsync(source.Token));

        Assert.AreEqual("mr", collection.All.Single().Code);
    }

    [TestMethod]
    public async Task ProviderListsAreCopied_SoALaterChangeDoesNotReachTheSnapshot()
    {
        var list = new List<Title> { Mr };
        var collection = Titles(new ScriptedProvider<Title>(_ => Task.FromResult<IReadOnlyList<Title>?>(list)));

        await collection.LoadAsync(TestContext.CancellationToken);
        list.Add(Mrs);

        Assert.HasCount(1, collection.All);
        Assert.IsFalse(collection.IsValidKey("mrs"));
    }

    [TestMethod]
    public async Task Clear_DuringALoad_DoesNotCancelIt()
    {
        var release = new TaskCompletionSource<IReadOnlyList<Title>?>();
        var collection = Titles(new ScriptedProvider<Title>(_ => release.Task));

        var load = collection.LoadAsync(TestContext.CancellationToken);
        collection.Clear();
        release.SetResult([Mr]);
        await load;

        Assert.IsTrue(collection.IsLoaded, "documented: a load in progress completes");
    }
}
