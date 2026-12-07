namespace ISynergy.Framework.EntityFramework.Entities;

/// <summary>
/// An entity with a decimal and a nullable decimal property.
/// </summary>
public class PriceEntity
{
    public Guid Id { get; set; }
    public decimal Amount { get; set; }
    public decimal? Discount { get; set; }
}
