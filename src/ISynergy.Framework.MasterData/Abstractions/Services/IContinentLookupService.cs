using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MasterData.Models;

namespace ISynergy.Framework.MasterData.Abstractions.Services;

/// <summary>Looks up continents by code. Lookups ignore case and never throw for a code that is not known.</summary>
public interface IContinentLookupService
{
    /// <summary>Gets every continent, ordered by <see cref="Continent.Code"/>.</summary>
    IReadOnlyList<Continent> All { get; }

    /// <summary>Finds a continent by its code.</summary>
    /// <param name="code">The code, for example <c>EUR</c>.</param>
    /// <param name="continent">The continent when found.</param>
    /// <returns><c>true</c> when the continent exists.</returns>
    bool TryGetByCode(string? code, [NotNullWhen(true)] out Continent? continent);
}
