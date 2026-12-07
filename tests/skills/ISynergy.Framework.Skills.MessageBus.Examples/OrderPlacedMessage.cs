using ISynergy.Framework.MessageBus.Abstractions.Messages.Base;

namespace ISynergy.Framework.Skills.MessageBus.Examples;

#region message-bus.message
/// <summary>The message published when an order is placed.</summary>
public sealed class OrderPlacedMessage : IBaseMessage
{
    /// <inheritdoc />
    public string Tag { get; set; } = "OrderPlaced";

    /// <inheritdoc />
    public string ContentType { get; set; } = "application/json";

    /// <summary>Gets or sets the order identifier.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Gets or sets the order amount.</summary>
    public decimal Amount { get; set; }
}
#endregion
