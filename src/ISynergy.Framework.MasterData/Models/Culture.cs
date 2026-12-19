namespace ISynergy.Framework.MasterData.Models;

/// <summary>
/// A culture: a language as written in a country, for example <c>nl-NL</c>. Cultures with a script in the code
/// (<c>bgc-Deva-IN</c>) are mostly not included; <c>en-US-posix</c> and <c>ca-ES-valencia</c> are.
/// </summary>
public sealed record Culture
{
    /// <summary>Gets the culture code, for example <c>nl-NL</c>. The key of a culture.</summary>
    public required string Code { get; init; }

    /// <summary>Gets the alpha-2 code of the country the culture belongs to, see <see cref="Country.Iso2"/>.</summary>
    public required string CountryIso2 { get; init; }

    /// <summary>Gets the English name of the language with its country, for example <c>Dutch (Netherlands)</c>.</summary>
    public required string Language { get; init; }

    /// <summary>Gets the ISO 639-1 language code where there is one, otherwise the ISO 639 code that the seed carries (up to three letters).</summary>
    public required string TwoLetterLanguageCode { get; init; }

    /// <summary>Gets the ISO 639-2 language code, three letters.</summary>
    public required string ThreeLetterLanguageCode { get; init; }
}
