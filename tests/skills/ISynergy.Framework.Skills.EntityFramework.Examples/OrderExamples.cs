using ISynergy.Framework.EntityFramework.Extensions;
using Microsoft.EntityFrameworkCore;

namespace ISynergy.Framework.Skills.EntityFramework.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-entity-framework/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
public static class OrderExamples
{
    public static async Task<int> AddOrderAsync(OrdersDataContext dataContext, string customerId, decimal amount, CancellationToken cancellationToken)
    {
#region entity-framework.insert
        var order = new Order
        {
            TenantId = AmbientTenant.Id,
            CustomerId = customerId,
            Amount = amount,
        };
        dataContext.Orders.Add(order);
        await dataContext.SaveChangesAsync(cancellationToken);
        return order.OrderId;
#endregion
    }

    public static async Task<bool> SoftDeleteAsync(OrdersDataContext dataContext, int orderId, CancellationToken cancellationToken)
    {
#region entity-framework.soft-delete
        Order? order = await dataContext.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId, cancellationToken);
        if (order is null)
            return false;

        order.IsDeleted = true;
        order.Version++;
        return await dataContext.SaveChangesAsync(cancellationToken) > 0;
#endregion
    }

    public static async Task<List<Order>> GetPageAsync(OrdersDataContext dataContext, int pageIndex, int pageSize, CancellationToken cancellationToken)
    {
#region entity-framework.paging
        return await dataContext.Orders
            .ToPage(order => order.OrderId, pageIndex, pageSize)
            .ToListAsync(cancellationToken);
#endregion
    }
}
