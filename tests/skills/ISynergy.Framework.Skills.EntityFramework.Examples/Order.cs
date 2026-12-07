using ISynergy.Framework.EntityFramework.Base;

namespace ISynergy.Framework.Skills.EntityFramework.Examples;

#region entity-framework.entity
public sealed class Order : BaseTenantEntity
{
    public int OrderId { get; set; }

    public string CustomerId { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}
#endregion
