namespace ISynergy.Framework.MasterData.Models;

/// <summary>
/// A currency with an ISO 4217 entry. It carries no exchange rate: a rate does not belong in a static list.
/// </summary>
public sealed record Currency
{
    /// <summary>Gets the ISO 4217 alphabetic code, for example <c>EUR</c>. The key of a currency.</summary>
    public required string Code { get; init; }

    /// <summary>Gets the English name of the currency.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the symbol, for example <c>€</c>; at most three characters.</summary>
    public required string Symbol { get; init; }
}
