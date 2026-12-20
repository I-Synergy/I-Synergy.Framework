using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Models;

namespace ISynergy.Framework.MasterData.Services;

/// <summary>Immutable, thread-safe <see cref="ICultureLookupService"/> over a fixed set of cultures.</summary>
internal sealed class CultureLookupService : ICultureLookupService
{
    private readonly FrozenDictionary<string, Culture> _byCode;
    private readonly FrozenDictionary<string, Culture[]> _byCountry;
    private readonly SearchIndex<Culture> _search;

    public CultureLookupService(Culture[] cultures)
    {
        All = Array.AsReadOnly(cultures);
        _byCode = cultures.ToFrozenDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
        _search = new SearchIndex<Culture>(
            cultures,
            c => [c.Code, c.TwoLetterLanguageCode, c.ThreeLetterLanguageCode],
            c => [c.Language, c.Code],
            c => c.Code);
        _byCountry = cultures
            .GroupBy(c => c.CountryIso2, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<Culture> All { get; }

    public bool TryGetByCode(string? code, [NotNullWhen(true)] out Culture? culture)
    {
        culture = null;
        return code is not null && _byCode.TryGetValue(code, out culture);
    }

    public IReadOnlyList<Culture> CulturesOf(string? iso2) =>
        iso2 is not null && _byCountry.TryGetValue(iso2, out var cultures) ? cultures : [];

    public IReadOnlyList<Culture> Search(string? text) => _search.Search(text);

    public bool IsValidCultureCode(string? code) => TryGetByCode(code, out _);
}
