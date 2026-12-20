using ISynergy.Framework.MasterData.Enumerations;

namespace ISynergy.Framework.MasterData.Models;

/// <summary>
/// A country or territory with an ISO 3166-1 entry. Other data refers to it by <see cref="Iso2"/>, never by a database number.
/// </summary>
public sealed record Country
{
    /// <summary>Gets the ISO 3166-1 alpha-2 code, for example <c>NL</c>. The key of a country.</summary>
    public required string Iso2 { get; init; }

    /// <summary>Gets the ISO 3166-1 alpha-3 code, for example <c>NLD</c>.</summary>
    public required string Iso3 { get; init; }

    /// <summary>Gets the ISO 3166-1 numeric code, for example <c>528</c>.</summary>
    public required int IsoNumeric { get; init; }

    /// <summary>Gets the English name of the country.</summary>
    public required string NameEnglish { get; init; }

    /// <summary>Gets the Dutch name of the country.</summary>
    public required string NameDutch { get; init; }

    /// <summary>Gets the English demonym of the inhabitants, or <c>-</c> where there are none.</summary>
    public required string Nationality { get; init; }

    /// <summary>Gets the capital, or <c>-</c> where the country has none (Tokelau).</summary>
    public required string Capital { get; init; }

    /// <summary>Gets the international dial prefix, digits only and without the plus sign, for example <c>31</c> or <c>1868</c>.</summary>
    public required string DialPrefix { get; init; }

    /// <summary>Gets the country code top-level domain including the dot, for example <c>.nl</c>.</summary>
    public required string TopLevelDomain { get; init; }

    /// <summary>Gets the anchored regular expression a postal code of this country matches, or an empty string when there is none.</summary>
    public required string PostalCodePattern { get; init; }

    /// <summary>Gets a value indicating whether the country is a member state of the European Union or a territory that is part of it.</summary>
    public required bool IsEuMember { get; init; }

    /// <summary>Gets the ISO 4217 code of the currency in use, for example <c>EUR</c>.</summary>
    public required string CurrencyCode { get; init; }

    /// <summary>Gets the code of the continent, see <see cref="Continent.Code"/>.</summary>
    public required string ContinentCode { get; init; }

    /// <summary>Gets the name of the country in a language.</summary>
    /// <param name="language">The language.</param>
    /// <returns><see cref="NameEnglish"/> or <see cref="NameDutch"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="language"/> is not a defined value.</exception>
    public string GetName(DisplayLanguages language) => language switch
    {
        DisplayLanguages.English => NameEnglish,
        DisplayLanguages.Dutch => NameDutch,
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };
}
