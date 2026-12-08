using ISynergy.Framework.EntityFramework.Entities;
using ISynergy.Framework.EntityFramework.Fixtures;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EntityFramework.Extensions;

/// <summary>
/// Tests for decimal precision and the paging helpers.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("These tests use EF Core DbContext instances and model-builder helpers that are reflection based.")]
[RequiresDynamicCode("These tests use EF Core DbContext instances and model-builder helpers that are reflection based.")]
public class PagingAndPrecisionTests
{
    private static readonly int[] ExpectedValues = [1, 2, 3];

    private static DbContextOptions<TestDataContext> NewOptions() =>
        new DbContextOptionsBuilder<TestDataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    [TestMethod]
    public void ApplyDecimalPrecision_NullableDecimal_SetsTheColumnType()
    {
        using var context = new DecimalPrecisionContext(new DbContextOptionsBuilder<DecimalPrecisionContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        var property = context.Model.FindEntityType(typeof(PriceEntity))!.FindProperty(nameof(PriceEntity.Discount))!;

        Assert.AreEqual("decimal(18, 4)", property.FindAnnotation("Relational:ColumnType")?.Value);
    }

    [TestMethod]
    public void ApplyDecimalPrecision_PrecisionConfiguredEarlier_IsKept()
    {
        using var context = new DecimalPrecisionContext(new DbContextOptionsBuilder<DecimalPrecisionContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        var property = context.Model.FindEntityType(typeof(PriceEntity))!.FindProperty(nameof(PriceEntity.Amount))!;

        Assert.AreEqual("decimal(10, 2)", property.FindAnnotation("Relational:ColumnType")?.Value);
    }

    [TestMethod]
    public void ToPage_PageIndexTimesSizeOverflows_ThrowsArgumentOutOfRange()
    {
        IQueryable<int> query = ExpectedValues.AsQueryable();

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => query.ToPage(int.MaxValue, 2));
    }

    [TestMethod]
    public async Task CountPagesAsync_ReturnsThePageCount()
    {
        using var context = new TestDataContext(NewOptions());
        context.TestEntities.AddRange(Enumerable.Range(0, 35).Select(_ => new TestEntity()));
        await context.SaveChangesAsync(TestContext.CancellationToken);

        var pages = await context.TestEntities.CountPagesAsync(10, TestContext.CancellationToken);

        Assert.AreEqual(4, pages);
    }

    [TestMethod]
    public async Task CountPagesAsync_CancelledToken_ThrowsOperationCanceled()
    {
        using var context = new TestDataContext(NewOptions());
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => context.TestEntities.CountPagesAsync(10, cancelled.Token));
    }

    public TestContext TestContext { get; set; } = null!;
}
