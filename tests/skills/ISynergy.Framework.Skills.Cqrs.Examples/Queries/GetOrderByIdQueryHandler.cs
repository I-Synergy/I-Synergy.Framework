using ISynergy.Framework.CQRS.Queries;

namespace ISynergy.Framework.Skills.Cqrs.Examples;

#region cqrs.query-handler
public sealed class GetOrderByIdQueryHandler(IOrderStore orders) : IQueryHandler<GetOrderByIdQuery, OrderResponse?>
{
    public Task<OrderResponse?> HandleAsync(GetOrderByIdQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return orders.FindAsync(query.OrderId, cancellationToken);
    }
}
#endregion
