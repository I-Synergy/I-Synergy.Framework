using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Models;

namespace ISynergy.Framework.MasterData.Services;

/// <summary>Immutable, thread-safe <see cref="ICurrencyLookupService"/> over a fixed set of currencies.</summary>
internal sealed class CurrencyLookupService : ICurrencyLookupService
{
    private readonly FrozenDictionary<string, Currency> _byCode;
    private readonly SearchIndex<Currency> _search;

    public CurrencyLookupService(Currency[] currencies)
    {
        All = Array.AsReadOnly(currencies);
        _byCode = currencies.ToFrozenDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
        _search = new SearchIndex<Currency>(currencies, c => [c.Code], c => [c.Name, c.Symbol], c => c.Code);
    }

    public IReadOnlyList<Currency> All { get; }

    public bool TryGetByCode(string? code, [NotNullWhen(true)] out Currency? currency)
    {
        currency = null;
        return code is not null && _byCode.TryGetValue(code, out currency);
    }

    public IReadOnlyList<Currency> Search(string? text) => _search.Search(text);

    public bool IsValidCurrencyCode(string? code) => TryGetByCode(code, out _);
}
