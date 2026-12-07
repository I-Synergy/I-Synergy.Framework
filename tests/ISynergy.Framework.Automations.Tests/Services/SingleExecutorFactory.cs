using ISynergy.Framework.Automations.Abstractions;

namespace ISynergy.Framework.Automations.Tests.Services;

/// <summary>
/// An executor factory that answers every action with the same executor.
/// </summary>
internal sealed class SingleExecutorFactory(IActionExecutor executor) : IActionExecutorFactory
{
    public IActionExecutor<TAction>? GetExecutor<TAction>() where TAction : IAction => null;

    public object? GetExecutor(IAction action) => executor;
}
