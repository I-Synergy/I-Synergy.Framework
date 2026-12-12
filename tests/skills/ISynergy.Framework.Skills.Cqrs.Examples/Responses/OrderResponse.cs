namespace ISynergy.Framework.Skills.Cqrs.Examples;

public sealed record OrderResponse(int OrderId, string CustomerId, decimal Amount);
