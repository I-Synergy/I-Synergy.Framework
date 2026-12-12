using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Actions;
using ISynergy.Framework.Automations.Services;
using Microsoft.Extensions.Logging;
using Moq;

namespace ISynergy.Framework.Automations.Tests.Services;

/// <summary>
/// Tests for <see cref="ActionService"/>.
/// </summary>
[TestClass]
public class ActionServiceTests
{
    public TestContext TestContext { get; set; } = null!;

    private Mock<IActionManager> _manager = null!;
    private ActionService _service = null!;

    [TestInitialize]
    public void Initialize()
    {
        _manager = new Mock<IActionManager>();
        _service = new ActionService(_manager.Object, Mock.Of<ILogger<ActionService>>());
    }

    [TestMethod]
    public async Task ExcecuteActionAsync_ActionThatFails_ThrowsTheFailure()
    {
        var action = new DelayAction(Guid.NewGuid(), TimeSpan.FromMilliseconds(-5));

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
            () => _service.ExcecuteActionAsync(action, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ExcecuteActionAsync_ActionThatSucceeds_IsMarkedExecuted()
    {
        var action = new DelayAction(Guid.NewGuid(), TimeSpan.Zero);

        await _service.ExcecuteActionAsync(action, TestContext.CancellationToken);

        _manager.Verify(m => m.SetActionExcecutedAsync(action.ActionId), Times.Once);
    }

    [TestMethod]
    public async Task CalculateTimespanAsync_OverdueScheduledAction_ReturnsNoNegativeExpiration()
    {
        var action = new ScheduledAction(Guid.NewGuid()) { ExecutionTime = DateTimeOffset.Now.AddMinutes(-10) };
        _manager.Setup(m => m.GetItemsAsync(It.IsAny<bool>())).ReturnsAsync(new List<IAction> { action });
        await _service.RefreshTasksAsync(TestContext.CancellationToken);

        var result = await _service.CalculateTimespanAsync(TestContext.CancellationToken);

        Assert.IsNotNull(result);
        Assert.AreSame(action, result.Value.UpcomingTask);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.Zero, result.Value.Expiration, "An overdue action is due now, not in the past.");
    }

    [TestMethod]
    public async Task CalculateTimespanAsync_EmptyQueue_ReturnsZeroWithoutTask()
    {
        var result = await _service.CalculateTimespanAsync(TestContext.CancellationToken);

        Assert.IsNotNull(result);
        Assert.IsNull(result.Value.UpcomingTask);
        Assert.AreEqual(TimeSpan.Zero, result.Value.Expiration);
    }
}
