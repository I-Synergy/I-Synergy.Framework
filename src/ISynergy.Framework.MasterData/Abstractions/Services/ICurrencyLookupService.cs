using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MasterData.Models;

namespace ISynergy.Framework.MasterData.Abstractions.Services;

/// <summary>Looks up currencies by their ISO 4217 code. Lookups ignore case and never throw for a code that is not known.</summary>
public interface ICurrencyLookupService
{
    /// <summary>Gets every currency, ordered by <see cref="Currency.Code"/>.</summary>
    IReadOnlyList<Currency> All { get; }

    /// <summary>Finds a currency by its ISO 4217 code.</summary>
    /// <param name="code">The code, for example <c>EUR</c>.</param>
    /// <param name="currency">The currency when found.</param>
    /// <returns><c>true</c> when the currency exists.</returns>
    bool TryGetByCode(string? code, [NotNullWhen(true)] out Currency? currency);

    /// <summary>Determines whether a value is the ISO 4217 code of a known currency. The value is not trimmed.</summary>
    /// <param name="code">The value to check, which may be <c>null</c>.</param>
    /// <returns><c>true</c> for a known code; <c>false</c> for anything else, including <c>null</c>.</returns>
    bool IsValidCurrencyCode(string? code);

    /// <summary>
    /// Searches the currencies by text. Case, accents and surrounding white space are ignored. It matches the ISO 4217 code, the English name and the symbol.
    /// </summary>
    /// <param name="text">The text, for example <c>eur</c>.</param>
    /// <returns>
    /// The matches, best first: a code, then a whole name, then a name that starts with the text, then a word that
    /// starts with it, then a name that contains it; alphabetical within a rank. Empty for a blank or <c>null</c> text.
    /// </returns>
    IReadOnlyList<Currency> Search(string? text);
}
