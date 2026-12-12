using ISynergy.Framework.CQRS.Abstractions.Commands;

namespace ISynergy.Framework.Skills.Cqrs.Examples;

#region cqrs.command-handler
public sealed class CreateOrderCommandHandler(IOrderStore orders) : ICommandHandler<CreateOrderCommand, int>
{
    public Task<int> HandleAsync(CreateOrderCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return orders.AddAsync(command.CustomerId, command.Amount, cancellationToken);
    }
}
#endregion
