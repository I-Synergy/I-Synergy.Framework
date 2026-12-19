namespace ISynergy.Framework.MasterData.Models;

/// <summary>A continent. The codes are this package's own (<c>EUR</c>, <c>AME</c>, <c>ASI</c>, <c>AFR</c>, <c>AUS</c>, <c>ANT</c>), not an ISO standard.</summary>
public sealed record Continent
{
    /// <summary>Gets the three-letter code, for example <c>EUR</c>. The key of a continent.</summary>
    public required string Code { get; init; }

    /// <summary>Gets the English name of the continent.</summary>
    public required string Name { get; init; }
}
