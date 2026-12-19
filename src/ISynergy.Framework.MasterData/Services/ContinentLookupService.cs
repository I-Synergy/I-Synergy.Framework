using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Models;

namespace ISynergy.Framework.MasterData.Services;

/// <summary>Immutable, thread-safe <see cref="IContinentLookupService"/> over a fixed set of continents.</summary>
internal sealed class ContinentLookupService : IContinentLookupService
{
    private readonly FrozenDictionary<string, Continent> _byCode;

    public ContinentLookupService(Continent[] continents)
    {
        All = Array.AsReadOnly(continents);
        _byCode = continents.ToFrozenDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<Continent> All { get; }

    public bool TryGetByCode(string? code, [NotNullWhen(true)] out Continent? continent)
    {
        continent = null;
        return code is not null && _byCode.TryGetValue(code, out continent);
    }
}
