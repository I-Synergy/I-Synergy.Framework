using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MasterData.Models;

namespace ISynergy.Framework.MasterData.Abstractions.Services;

/// <summary>Looks up cultures by code. Lookups ignore case and never throw for a code that is not known.</summary>
public interface ICultureLookupService
{
    /// <summary>Gets every culture, ordered by <see cref="Culture.Code"/>.</summary>
    IReadOnlyList<Culture> All { get; }

    /// <summary>Finds a culture by its code.</summary>
    /// <param name="code">The code, for example <c>nl-NL</c>.</param>
    /// <param name="culture">The culture when found.</param>
    /// <returns><c>true</c> when the culture exists.</returns>
    bool TryGetByCode(string? code, [NotNullWhen(true)] out Culture? culture);

    /// <summary>Gets the cultures of a country.</summary>
    /// <param name="iso2">The alpha-2 code of the country, for example <c>BE</c>.</param>
    /// <returns>The cultures, ordered by code; empty for a country without cultures or a code that is not known.</returns>
    IReadOnlyList<Culture> CulturesOf(string? iso2);

    /// <summary>Determines whether a value is the code of a known culture. The value is not trimmed.</summary>
    /// <param name="code">The value to check, which may be <c>null</c>.</param>
    /// <returns><c>true</c> for a known code; <c>false</c> for anything else, including <c>null</c>.</returns>
    bool IsValidCultureCode(string? code);

    /// <summary>
    /// Searches the cultures by text. Case, accents and surrounding white space are ignored. It matches the culture code, the two and three letter language codes and the language name.
    /// </summary>
    /// <param name="text">The text, for example <c>nl</c>.</param>
    /// <returns>
    /// The matches, best first: a code, then a whole name, then a name that starts with the text, then a word that
    /// starts with it, then a name that contains it; alphabetical within a rank. Empty for a blank or <c>null</c> text.
    /// </returns>
    IReadOnlyList<Culture> Search(string? text);
}
