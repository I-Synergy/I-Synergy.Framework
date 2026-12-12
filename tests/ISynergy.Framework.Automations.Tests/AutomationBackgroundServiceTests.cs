using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.BackgroundServices;
using ISynergy.Framework.Automations.Options;
using ISynergy.Framework.Automations.Tests.Fixtures;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace ISynergy.Framework.Automations.Tests;

/// <summary>
/// Tests for the refresh schedule of <see cref="AutomationBackgroundService"/>.
/// </summary>
[TestClass]
public class AutomationBackgroundServiceTests
{
    private Mock<IAutomationService> _service = null!;

    [TestInitialize]
    public void Initialize()
    {
        _service = new Mock<IAutomationService>();
        _service
            .Setup(s => s.RefreshAutomationsAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private AutomationBackgroundService Create(TimeSpan refreshRate, FakeTimeProvider timeProvider) =>
        new(
            _service.Object,
            Mock.Of<ILogger<AutomationBackgroundService>>(),
            Microsoft.Extensions.Options.Options.Create(new AutomationOptions { DefaultRefreshRate = refreshRate }),
            timeProvider);

    [TestMethod]
    public async Task StartAsync_WithRefreshRate_RefreshesAgainEachRate()
    {
        var timeProvider = new FakeTimeProvider();
        using var service = Create(TimeSpan.FromMinutes(5), timeProvider);

        await service.StartAsync(CancellationToken.None);
        timeProvider.Advance(TimeSpan.FromMinutes(12));

        _service.Verify(s => s.RefreshAutomationsAsync(It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [TestMethod]
    public async Task StartAsync_WithoutRefreshRate_RefreshesOnlyOnce()
    {
        var timeProvider = new FakeTimeProvider();
        using var service = Create(TimeSpan.Zero, timeProvider);

        await service.StartAsync(CancellationToken.None);
        timeProvider.Advance(TimeSpan.FromDays(1));

        _service.Verify(s => s.RefreshAutomationsAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task StopAsync_AfterStart_StopsPeriodicRefresh()
    {
        var timeProvider = new FakeTimeProvider();
        using var service = Create(TimeSpan.FromMinutes(5), timeProvider);

        await service.StartAsync(CancellationToken.None);
        await service.StopAsync(CancellationToken.None);
        timeProvider.Advance(TimeSpan.FromHours(1));

        _service.Verify(s => s.RefreshAutomationsAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
