using ISynergy.Framework.CQRS.Commands;

namespace ISynergy.Framework.Skills.Cqrs.Examples;

#region cqrs.command
public sealed record CreateOrderCommand(string CustomerId, decimal Amount) : ICommand<int>;
#endregion
