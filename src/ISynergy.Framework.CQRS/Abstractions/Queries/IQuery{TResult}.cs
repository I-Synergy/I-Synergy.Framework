namespace ISynergy.Framework.CQRS.Queries;

/// <summary>
/// Query interface with specified result type
/// </summary>
/// <typeparam name="TResult">The type of query result.</typeparam>
public interface IQuery<TResult>
{
    /// <summary>
    /// Gets the CLR type of the result produced when the query is handled.
    /// </summary>
    /// <remarks>
    /// Default implementation, so existing query types do not change. Dispatchers still resolve the handler from the closed query type.
    /// </remarks>
    Type ResultType => typeof(TResult);
}
