namespace ISynergy.Framework.CQRS.Commands;

/// <summary>
/// Command interface with result
/// </summary>
/// <typeparam name="TResult">The type of the result produced when the command is handled.</typeparam>
public interface ICommand<TResult> : ICommand
{
    /// <summary>
    /// Gets the CLR type of the result produced when the command is handled.
    /// </summary>
    /// <remarks>
    /// Default implementation, so existing command types do not change. Dispatchers still resolve the handler from the closed command type.
    /// </remarks>
    Type ResultType => typeof(TResult);
}
