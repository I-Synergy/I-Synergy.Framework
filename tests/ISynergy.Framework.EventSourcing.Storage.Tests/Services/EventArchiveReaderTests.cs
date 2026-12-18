using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.EntityFramework;
using ISynergy.Framework.EventSourcing.EntityFramework.Options;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EventSourcing.Storage.Tests.Services;

[TestClass]
[RequiresUnreferencedCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
[RequiresDynamicCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
public class EventArchiveReaderTests
{
    private const string StreamType = "Order";

    private Guid _ambientTenant;
    private EventSourcingDbContext _context = null!;

    [TestInitialize]
    public void Setup()
    {
        _ambientTenant = Guid.NewGuid();
        var tenantService = Mock.Of<ITenantService>(t => t.TenantId == _ambientTenant);
        _context = new EventSourcingDbContext(
            new DbContextOptionsBuilder<EventSourcingDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options,
            tenantService);
    }

    [TestCleanup]
    public void Cleanup() => _context.Dispose();

    private EventArchiveReader CreateReader(TenantGuardModes mode, Guid? ambient = null)
    {
        var tenantService = Mock.Of<ITenantService>(t => t.TenantId == (ambient ?? _ambientTenant));
        var guard = new EventSourcingTenantGuard(
            tenantService,
            Microsoft.Extensions.Options.Options.Create(new EventSourcingTenantGuardOptions { Mode = mode }),
            NullLogger<EventSourcingTenantGuard>.Instance);

        return new EventArchiveReader(_context, Mock.Of<IEventArchiveStorage>(), guard);
    }

    [TestMethod]
    public async Task GetFullHistoryAsync_TenantMismatchWithAmbient_Throws()
    {
        var reader = CreateReader(TenantGuardModes.Ambient);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            reader.GetFullHistoryAsync(Guid.NewGuid(), StreamType, Guid.NewGuid(), TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task GetFullHistoryAsync_TenantMatchesAmbient_Passes()
    {
        var reader = CreateReader(TenantGuardModes.Ambient);

        var history = await reader.GetFullHistoryAsync(_ambientTenant, StreamType, Guid.NewGuid(), TestContext.CancellationToken);

        Assert.IsEmpty(history);
    }

    [TestMethod]
    public async Task GetFullHistoryAsync_NoAmbientTenant_IsAllowedInAmbientMode()
    {
        var reader = CreateReader(TenantGuardModes.Ambient, ambient: Guid.Empty);

        var history = await reader.GetFullHistoryAsync(Guid.NewGuid(), StreamType, Guid.NewGuid(), TestContext.CancellationToken);

        Assert.IsEmpty(history);
    }

    [TestMethod]
    public async Task GetFullHistoryAsync_NoAmbientTenant_IsRefusedInStrictMode()
    {
        var reader = CreateReader(TenantGuardModes.Strict, ambient: Guid.Empty);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            reader.GetFullHistoryAsync(Guid.NewGuid(), StreamType, Guid.NewGuid(), TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task GetFullHistoryAsync_TenantMismatch_PassesInsideSystemScope()
    {
        var reader = CreateReader(TenantGuardModes.Ambient);

        using (EventSourcingSystemScope.Begin("test: cross-tenant read"))
        {
            var history = await reader.GetFullHistoryAsync(Guid.NewGuid(), StreamType, Guid.NewGuid(), TestContext.CancellationToken);

            Assert.IsEmpty(history);
        }
    }

    [TestMethod]
    public async Task GetFullHistoryAsync_TenantMismatch_PassesInOffMode()
    {
        var reader = CreateReader(TenantGuardModes.Off);

        var history = await reader.GetFullHistoryAsync(Guid.NewGuid(), StreamType, Guid.NewGuid(), TestContext.CancellationToken);

        Assert.IsEmpty(history);
    }

    public TestContext TestContext { get; set; }
}
