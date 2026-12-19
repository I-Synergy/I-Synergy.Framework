using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MasterData.Abstractions.Services;

namespace ISynergy.Framework.MasterData.Services;

/// <summary>
/// The <see cref="IMasterDataCollection{TItem, TKey}"/> over a provider. A load builds an immutable snapshot that replaces
/// the previous one atomically; reads take no lock.
/// </summary>
/// <typeparam name="TItem">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the key.</typeparam>
internal sealed class MasterDataCollection<TItem, TKey> : IMasterDataCollection<TItem, TKey>
    where TItem : class
    where TKey : notnull
{
    private readonly IMasterDataProvider<TItem> _provider;
    private readonly Func<TItem, TKey> _keySelector;
    private readonly TimeSpan? _expiry;
    private readonly Func<TItem, string[]>? _searchTexts;
    private readonly TimeProvider _timeProvider;

    // Serializes loads. A call that waited while another load succeeded does not load again, so concurrent calls share one load
    // and each call keeps its own cancellation token.
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _loadCount;
    private volatile Snapshot? _snapshot;

    /// <summary>Creates the collection.</summary>
    /// <param name="provider">The provider that supplies the items.</param>
    /// <param name="keySelector">Selects the key of an item.</param>
    /// <param name="expiry">How long a snapshot is fresh, or <c>null</c> when it never expires.</param>
    /// <param name="searchTexts">The texts of an item that <see cref="Search"/> matches, or <c>null</c> when the collection is not searchable.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <exception cref="ArgumentNullException">A required argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="expiry"/> is zero or negative.</exception>
    internal MasterDataCollection(
        IMasterDataProvider<TItem> provider,
        Func<TItem, TKey> keySelector,
        TimeSpan? expiry,
        Func<TItem, string[]>? searchTexts,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (expiry is not null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(expiry.Value, TimeSpan.Zero, nameof(expiry));
        }

        _provider = provider;
        _keySelector = keySelector;
        _expiry = expiry;
        _searchTexts = searchTexts;
        _timeProvider = timeProvider;
    }

    public bool IsLoaded => _snapshot is not null;

    public DateTimeOffset? LoadedAt => _snapshot?.LoadedAt;

    public bool IsExpired
    {
        get
        {
            var snapshot = _snapshot;

            return snapshot is not null && _expiry is not null && _timeProvider.GetUtcNow() - snapshot.LoadedAt >= _expiry.Value;
        }
    }

    public bool IsSearchable => _searchTexts is not null;

    public IReadOnlyList<TItem> All => Current.Items;

    public bool TryGetByKey(TKey key, [NotNullWhen(true)] out TItem? item) => Current.ByKey.TryGetValue(key, out item);

    public bool IsValidKey(TKey key) => Current.ByKey.ContainsKey(key);

    public IReadOnlyList<TItem> Search(string? text)
    {
        if (!IsSearchable)
        {
            throw new NotSupportedException($"The master data collection of {typeof(TItem).Name} was registered without searchable text.");
        }

        return Current.Index!.Search(text);
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var observed = Interlocked.Read(ref _loadCount);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (_snapshot is not null && Interlocked.Read(ref _loadCount) != observed)
            {
                return;
            }

            var items = await _provider.LoadAsync(cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"The provider of {typeof(TItem).Name} returned no list.");

            _snapshot = Build(items);
            Interlocked.Increment(ref _loadCount);
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task EnsureLoadedAsync(CancellationToken cancellationToken = default) =>
        !IsLoaded || IsExpired ? LoadAsync(cancellationToken) : Task.CompletedTask;

    public void Clear() => _snapshot = null;

    private Snapshot Current =>
        _snapshot ?? throw new InvalidOperationException($"The master data collection of {typeof(TItem).Name} is not loaded. Call LoadAsync first.");

    private Snapshot Build(IReadOnlyList<TItem> items)
    {
        var comparer = typeof(TKey) == typeof(string) ? (IEqualityComparer<TKey>)(object)StringComparer.OrdinalIgnoreCase : null;
        var byKey = new Dictionary<TKey, TItem>(items.Count, comparer);

        foreach (var item in items)
        {
            if (item is null)
            {
                throw new InvalidOperationException($"The provider of {typeof(TItem).Name} returned a null item.");
            }

            var key = _keySelector(item);

            if (key is null)
            {
                throw new InvalidOperationException($"The key of an item of {typeof(TItem).Name} is null.");
            }

            if (!byKey.TryAdd(key, item))
            {
                throw new InvalidOperationException($"The provider of {typeof(TItem).Name} returned more than one item with the key '{key}'.");
            }
        }

        var index = _searchTexts is null
            ? null
            : new SearchIndex<TItem>(items, _ => [], _searchTexts, item => _searchTexts(item).FirstOrDefault() ?? string.Empty);

        return new Snapshot([.. items], byKey.ToFrozenDictionary(comparer), index, _timeProvider.GetUtcNow());
    }

    private sealed record Snapshot(IReadOnlyList<TItem> Items, FrozenDictionary<TKey, TItem> ByKey, SearchIndex<TItem>? Index, DateTimeOffset LoadedAt);
}
