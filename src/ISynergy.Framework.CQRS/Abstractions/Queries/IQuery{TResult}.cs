namespace ISynergy.Framework.CQRS.Queries;

/// <summary>
/// Query interface with specified result type
/// </summary>
/// <typeparam name="TResult">
/// The type of query result. The type parameter is a marker: dispatchers resolve the handler from
/// the closed query type, so no member has to use it.
/// </typeparam>
public interface IQuery<TResult>
{
}
