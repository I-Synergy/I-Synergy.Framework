using ISynergy.Framework.EventSourcing.Abstractions.Events;

namespace ISynergy.Framework.Skills.EventSourcing.Examples;

#region event-sourcing.event
/// <summary>Raised when an order is placed.</summary>
public sealed record OrderPlaced(Guid EventId, DateTimeOffset OccurredAt, Guid OrderId, decimal Amount) : IDomainEvent;
#endregion
