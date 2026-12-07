using ISynergy.Framework.CQRS.Commands;

namespace ISynergy.Framework.Skills.Cqrs.Examples;

#region cqrs.void-command
public sealed record CancelOrderCommand(int OrderId) : ICommand;
#endregion
