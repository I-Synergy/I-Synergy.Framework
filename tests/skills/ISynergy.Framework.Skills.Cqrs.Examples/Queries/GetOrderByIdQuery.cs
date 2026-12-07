using ISynergy.Framework.CQRS.Queries;

namespace ISynergy.Framework.Skills.Cqrs.Examples;

#region cqrs.query
public sealed record GetOrderByIdQuery(int OrderId) : IQuery<OrderResponse?>;
#endregion
