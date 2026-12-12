using System.Text.Json;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.Aggregates;

namespace ISynergy.Framework.Skills.EventSourcing.Examples;

#region event-sourcing.aggregate
/// <summary>An order whose state is rebuilt from OrderPlaced events.</summary>
public sealed class Order : AggregateRoot<Guid>
{
    /// <summary>Gets the amount of the order.</summary>
    public decimal Amount { get; private set; }

    /// <summary>Places the order. Raises OrderPlaced; the repository persists it.</summary>
    public void Place(Guid orderId, decimal amount)
    {
        if (Id != Guid.Empty)
            throw new InvalidOperationException("The order was already placed.");

        Apply(new OrderPlaced(Guid.NewGuid(), DateTimeOffset.UtcNow, orderId, amount));
    }

    /// <inheritdoc />
    protected override void When(IDomainEvent @event)
    {
        if (@event is OrderPlaced placed)
        {
            Id = placed.OrderId;
            Amount = placed.Amount;
        }
    }

    /// <inheritdoc />
    public override string GetSnapshotData() => JsonSerializer.Serialize(Amount, OrderJsonContext.Default.Decimal);

    /// <inheritdoc />
    public override void RestoreState(string json) => Amount = JsonSerializer.Deserialize(json, OrderJsonContext.Default.Decimal);
}
#endregion
