// Covers the obsolete delegate overload of ApplyTenantFilters.
#pragma warning disable CS0618
using ISynergy.Framework.EntityFramework.Entities;
using ISynergy.Framework.EntityFramework.Fixtures;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EntityFramework.Extensions;

/// <summary>
/// Tests for the tenant query filter, including the model that EF Core caches per context type.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("These tests use EF Core DbContext instances and model-builder helpers that are reflection based.")]
[RequiresDynamicCode("These tests use EF Core DbContext instances and model-builder helpers that are reflection based.")]
public class TenantFilterTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static DbContextOptions<TestDataContext> NewOptions() =>
        new DbContextOptionsBuilder<TestDataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    private static void SeedBothTenants(DbContextOptions<TestDataContext> options)
    {
        using var seed = new TestDataContext(options);
        seed.TestTenantEntities.AddRange(
            new TestTenantEntity { Id = Guid.NewGuid(), TenantId = TenantA },
            new TestTenantEntity { Id = Guid.NewGuid(), TenantId = TenantB });
        seed.SaveChanges();
    }

    [TestMethod]
    public void ApplyTenantFilters_StaticMethodGroupAsTenantSource_BuildsTheModel()
    {
        using var context = new TestDataContextWithStaticTenantFilter(NewOptions());

        Assert.IsNotNull(context.Model);
    }

    [TestMethod]
    public async Task ApplyTenantFilters_ContextOverloadWithTwoContextsSharingTheModel_EachSeesItsOwnTenant()
    {
        var options = NewOptions();
        SeedBothTenants(options);

        using var contextA = new TestDataContextWithContextTenantFilter(options) { CurrentTenantId = TenantA };
        using var contextB = new TestDataContextWithContextTenantFilter(options) { CurrentTenantId = TenantB };

        var forA = await contextA.TestTenantEntities.ToListAsync(TestContext.CancellationToken);
        var forB = await contextB.TestTenantEntities.ToListAsync(TestContext.CancellationToken);

        Assert.IsTrue(forA.All(e => e.TenantId == TenantA), "The first context must only see tenant A.");
        Assert.IsTrue(forB.All(e => e.TenantId == TenantB), "The second context must only see tenant B.");
    }

    [TestMethod]
    public async Task ApplyTenantFilters_DelegateCapturingTheFirstContext_LeaksTheFirstTenantToTheSecondContext()
    {
        // Documents the delegate overload: the model is cached per context type, so the delegate
        // built for the first context keeps its captured state for every later context.
        var options = NewOptions();
        SeedBothTenants(options);
        var tenantOfFirstContext = new TenantState { Id = TenantA };
        var tenantOfSecondContext = new TenantState { Id = TenantB };

        using (var first = new TestDataContextWithTenantFilter(options, () => tenantOfFirstContext.Id))
            _ = await first.TestTenantEntities.ToListAsync(TestContext.CancellationToken);

        using var second = new TestDataContextWithTenantFilter(options, () => tenantOfSecondContext.Id);
        var forSecond = await second.TestTenantEntities.ToListAsync(TestContext.CancellationToken);

        Assert.IsTrue(forSecond.All(e => e.TenantId == TenantA), "The cached model reads the first context's tenant.");
    }

    [TestMethod]
    public async Task ApplyTenantFilters_ContextOverloadOverScopedSource_FollowsEachContextsSource()
    {
        var options = NewOptions();
        SeedBothTenants(options);

        using (var first = new TestDataContextWithContextTenantFilter(options) { CurrentTenantId = TenantA })
            _ = await first.TestTenantEntities.ToListAsync(TestContext.CancellationToken);

        // Built after the model was cached for the first context.
        using var second = new TestDataContextWithContextTenantFilter(options) { CurrentTenantId = TenantB };
        var rows = await second.TestTenantEntities.ToListAsync(TestContext.CancellationToken);

        Assert.AreEqual(TenantB, rows.Single().TenantId);
    }

    [TestMethod]
    public async Task ApplyTenantFilters_EmptyTenant_MatchesNoRows_EvenWhenRowsStoreGuidEmpty()
    {
        // Fail closed: a tenantless context (Guid.Empty) must not see rows stored with TenantId == Guid.Empty.
        var options = NewOptions();
        using (var seed = new TestDataContext(options))
        {
            seed.TestTenantEntities.AddRange(
                new TestTenantEntity { Id = Guid.NewGuid(), TenantId = Guid.Empty },
                new TestTenantEntity { Id = Guid.NewGuid(), TenantId = TenantA });
            seed.SaveChanges();
        }

        using var context = new TestDataContextWithContextTenantFilter(options) { CurrentTenantId = Guid.Empty };

        var rows = await context.TestTenantEntities.ToListAsync(TestContext.CancellationToken);

        Assert.IsEmpty(rows, "A tenantless context must match no tenant-scoped rows.");
    }

    /// <summary>
    /// A mutable tenant holder captured by the delegate.
    /// </summary>
    private sealed class TenantState
    {
        public Guid Id { get; set; }
    }
}
