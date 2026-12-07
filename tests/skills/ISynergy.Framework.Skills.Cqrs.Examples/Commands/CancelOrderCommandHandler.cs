using ISynergy.Framework.CQRS.Commands;

namespace ISynergy.Framework.Skills.Cqrs.Examples;

#region cqrs.void-command-handler
public sealed class CancelOrderCommandHandler(IOrderStore orders) : ICommandHandler<CancelOrderCommand>
{
    public Task HandleAsync(CancelOrderCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return orders.CancelAsync(command.OrderId, cancellationToken);
    }
}
#endregion
