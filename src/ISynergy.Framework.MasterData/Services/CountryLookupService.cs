using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Enumerations;
using ISynergy.Framework.MasterData.Models;

namespace ISynergy.Framework.MasterData.Services;

/// <summary>Immutable, thread-safe <see cref="ICountryLookupService"/> over a fixed set of countries.</summary>
internal sealed class CountryLookupService : ICountryLookupService
{
    /// <summary>The longest value that is matched against a postal code pattern; the longest real postal code is far shorter.</summary>
    private const int MaxPostalCodeLength = 32;

    private static readonly TimeSpan DefaultMatchTimeout = TimeSpan.FromMilliseconds(100);

    private readonly TimeSpan _matchTimeout;

    private readonly FrozenDictionary<string, Country> _byIso2;
    private readonly FrozenDictionary<string, Country> _byIso3;
    private readonly FrozenDictionary<int, Country> _byNumeric;
    private readonly FrozenDictionary<string, Country[]> _byCurrency;
    private readonly FrozenDictionary<string, Country[]> _byContinent;

    private readonly Country[] _orderedEnglish;
    private readonly Country[] _orderedDutch;
    private readonly SearchIndex<Country> _search;

    // Compiled on first use per country: most applications validate the postal codes of a handful of countries.
    private readonly ConcurrentDictionary<string, Regex> _patterns = new(StringComparer.OrdinalIgnoreCase);

    public CountryLookupService(Country[] countries)
        : this(countries, DefaultMatchTimeout)
    {
    }

    internal CountryLookupService(Country[] countries, TimeSpan matchTimeout)
    {
        _matchTimeout = matchTimeout;
        _orderedEnglish = [.. countries.OrderBy(c => SearchText.Fold(c.NameEnglish), StringComparer.Ordinal)];
        _orderedDutch = [.. countries.OrderBy(c => SearchText.Fold(c.NameDutch), StringComparer.Ordinal)];
        _search = new SearchIndex<Country>(
            countries,
            c => [c.Iso2, c.Iso3, c.IsoNumeric.ToString(System.Globalization.CultureInfo.InvariantCulture), c.IsoNumeric.ToString("D3", System.Globalization.CultureInfo.InvariantCulture)],
            c => [c.NameEnglish, c.NameDutch, c.Capital == "-" ? string.Empty : c.Capital],
            c => c.NameEnglish);
        All = Array.AsReadOnly(countries);
        _byIso2 = countries.ToFrozenDictionary(c => c.Iso2, StringComparer.OrdinalIgnoreCase);
        _byIso3 = countries.ToFrozenDictionary(c => c.Iso3, StringComparer.OrdinalIgnoreCase);
        _byNumeric = countries.ToFrozenDictionary(c => c.IsoNumeric);
        _byCurrency = Group(countries, c => c.CurrencyCode);
        _byContinent = Group(countries, c => c.ContinentCode);
    }

    public IReadOnlyList<Country> All { get; }

    public bool TryGetByIso2(string? iso2, [NotNullWhen(true)] out Country? country)
    {
        country = null;
        return iso2 is not null && _byIso2.TryGetValue(iso2, out country);
    }

    public bool TryGetByIso3(string? iso3, [NotNullWhen(true)] out Country? country)
    {
        country = null;
        return iso3 is not null && _byIso3.TryGetValue(iso3, out country);
    }

    public bool TryGetByNumeric(int numeric, [NotNullWhen(true)] out Country? country) =>
        _byNumeric.TryGetValue(numeric, out country);

    public IReadOnlyList<Country> ForCurrency(string? currencyCode) =>
        currencyCode is not null && _byCurrency.TryGetValue(currencyCode, out var countries) ? countries : [];

    public IReadOnlyList<Country> ForContinent(string? continentCode) =>
        continentCode is not null && _byContinent.TryGetValue(continentCode, out var countries) ? countries : [];

    public IReadOnlyList<Country> AllOrderedBy(DisplayLanguages language) => language switch
    {
        DisplayLanguages.English => Array.AsReadOnly(_orderedEnglish),
        DisplayLanguages.Dutch => Array.AsReadOnly(_orderedDutch),
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };

    public IReadOnlyList<Country> Search(string? text) => _search.Search(text);

    public bool IsValidCountryCode(string? iso2) => TryGetByIso2(iso2, out _);

    public bool IsValidPostalCode(string? iso2, string? postalCode)
    {
        // A control character is never part of a postal code, and a pattern's '$' would accept a trailing line feed.
        if (string.IsNullOrWhiteSpace(postalCode) || postalCode.Length > MaxPostalCodeLength || postalCode.Any(char.IsControl) || !TryGetByIso2(iso2, out var country))
        {
            return false;
        }

        if (country.PostalCodePattern.Length == 0)
        {
            return true;
        }

        var regex = _patterns.GetOrAdd(
            country.Iso2,
            static (_, state) => new Regex(state.Pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant, state.Timeout),
            (Pattern: country.PostalCodePattern, Timeout: _matchTimeout));

        try
        {
            return regex.IsMatch(postalCode);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private static FrozenDictionary<string, Country[]> Group(Country[] countries, Func<Country, string> key) =>
        countries
            .GroupBy(key, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);
}
