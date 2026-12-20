using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MasterData.Enumerations;
using ISynergy.Framework.MasterData.Models;

namespace ISynergy.Framework.MasterData.Abstractions.Services;

/// <summary>
/// Looks up countries by their ISO codes. Lookups ignore the case of a code and never throw for a code that is not known.
/// </summary>
public interface ICountryLookupService
{
    /// <summary>Gets every country, ordered by <see cref="Country.Iso2"/>.</summary>
    IReadOnlyList<Country> All { get; }

    /// <summary>Finds a country by its ISO 3166-1 alpha-2 code.</summary>
    /// <param name="iso2">The code, for example <c>nl</c> or <c>NL</c>.</param>
    /// <param name="country">The country when found.</param>
    /// <returns><c>true</c> when the country exists.</returns>
    bool TryGetByIso2(string? iso2, [NotNullWhen(true)] out Country? country);

    /// <summary>Finds a country by its ISO 3166-1 alpha-3 code.</summary>
    /// <param name="iso3">The code, for example <c>NLD</c>.</param>
    /// <param name="country">The country when found.</param>
    /// <returns><c>true</c> when the country exists.</returns>
    bool TryGetByIso3(string? iso3, [NotNullWhen(true)] out Country? country);

    /// <summary>Finds a country by its ISO 3166-1 numeric code.</summary>
    /// <param name="numeric">The code, for example <c>528</c>.</param>
    /// <param name="country">The country when found.</param>
    /// <returns><c>true</c> when the country exists.</returns>
    bool TryGetByNumeric(int numeric, [NotNullWhen(true)] out Country? country);

    /// <summary>Gets the countries that use a currency.</summary>
    /// <param name="currencyCode">The ISO 4217 code, for example <c>EUR</c>.</param>
    /// <returns>The countries, ordered by alpha-2 code; empty for a code that is not known.</returns>
    IReadOnlyList<Country> ForCurrency(string? currencyCode);

    /// <summary>Gets the countries on a continent.</summary>
    /// <param name="continentCode">The continent code, for example <c>EUR</c>.</param>
    /// <returns>The countries, ordered by alpha-2 code; empty for a code that is not known.</returns>
    IReadOnlyList<Country> ForContinent(string? continentCode);

    /// <summary>Determines whether a value is the ISO 3166-1 alpha-2 code of a known country. The value is not trimmed.</summary>
    /// <param name="iso2">The value to check, which may be <c>null</c>.</param>
    /// <returns><c>true</c> for a known code; <c>false</c> for anything else, including <c>null</c> and an empty string.</returns>
    bool IsValidCountryCode(string? iso2);

    /// <summary>
    /// Determines whether a value is an acceptable postal code for a country. The value is matched against the country's
    /// <see cref="Country.PostalCodePattern"/> with a match timeout, so a hostile value cannot stall the caller.
    /// </summary>
    /// <param name="iso2">The alpha-2 code of the country.</param>
    /// <param name="postalCode">The postal code as the user typed it, which may be <c>null</c>.</param>
    /// <returns>
    /// <c>false</c> when the country is not known, the value is empty, too long, contains a control character (a line feed included), or does not match the pattern.
    /// <c>true</c> when it matches, and also for a country without a pattern, where nothing can refute a non-empty value.
    /// </returns>
    bool IsValidPostalCode(string? iso2, string? postalCode);

    /// <summary>Gets every country, ordered by its name in a language. Accents and case are ignored in the order.</summary>
    /// <param name="language">The language of the names to order by.</param>
    /// <returns>The countries, for example to fill a picker.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="language"/> is not a defined value.</exception>
    IReadOnlyList<Country> AllOrderedBy(DisplayLanguages language);

    /// <summary>
    /// Searches the countries by text. Case, accents and surrounding white space are ignored. It matches the ISO codes
    /// (alpha-2, alpha-3, numeric), the English and Dutch names and the capital.
    /// </summary>
    /// <param name="text">The text, for example <c>belg</c>, <c>curacao</c> or <c>528</c>.</param>
    /// <returns>
    /// The matches, best first: a code, then a whole name, then a name that starts with the text, then a word that
    /// starts with it, then a name that contains it; alphabetical by English name within a rank. Empty for a blank or <c>null</c> text.
    /// </returns>
    IReadOnlyList<Country> Search(string? text);
}
