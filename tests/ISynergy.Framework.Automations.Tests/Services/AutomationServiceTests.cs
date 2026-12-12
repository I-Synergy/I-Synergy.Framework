using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Actions;
using ISynergy.Framework.Automations.Services;
using ISynergy.Framework.Automations.Services.Executors;
using ISynergy.Framework.Automations.Tests.Fixtures;
using Microsoft.Extensions.Logging;
using Moq;
using System.Collections.Concurrent;

namespace ISynergy.Framework.Automations.Tests.Services;

/// <summary>
/// Tests for <see cref="AutomationService.ExecuteAsync"/>: failures, timeouts and nested automations.
/// </summary>
[TestClass]
public class AutomationServiceTests
{
    private Mock<IAutomationManager> _manager = null!;
    private Mock<IAutomationConditionValidator> _validator = null!;
    private Mock<IActionQueueBuilder> _queueBuilder = null!;
    private Customer _value = null!;

    [TestInitialize]
    public void Initialize()
    {
        _manager = new Mock<IAutomationManager>();
        _validator = new Mock<IAutomationConditionValidator>();
        _validator.Setup(v => v.ValidateConditionsAsync(It.IsAny<Automation>(), It.IsAny<object>())).ReturnsAsync(true);
        _queueBuilder = new Mock<IActionQueueBuilder>();
        _value = new Customer { Name = "Test", Email = "test@demo.com", Age = 18 };
    }

    private static Automation ActiveAutomation() => new() { IsActive = true };

    private static BlockingCollection<Func<Task>> Queue(params Func<Task>[] tasks)
    {
        var queue = new BlockingCollection<Func<Task>>();
        foreach (var task in tasks)
            queue.Add(task);
        queue.CompleteAdding();
        return queue;
    }

    private AutomationService Create() =>
        new(_manager.Object, _validator.Object, _queueBuilder.Object, Mock.Of<ILogger<AutomationService>>());

    [TestMethod]
    public async Task ExecuteAsync_ActionThatFails_ReturnsNotSucceeded()
    {
        var automation = ActiveAutomation();
        _queueBuilder
            .Setup(q => q.BuildQueueAsync(automation, _value, It.IsAny<CancellationTokenSource>()))
            .ReturnsAsync(Queue(() => throw new InvalidOperationException("boom")));

        using var cts = new CancellationTokenSource();
        var result = await Create().ExecuteAsync(automation, _value, cts);

        Assert.IsFalse(result.Succeeded);
    }

    [TestMethod]
    public async Task ExecuteAsync_TimeoutCancelsTheRun_ThrowsOperationCanceled()
    {
        var automation = ActiveAutomation();
        using var cts = new CancellationTokenSource();
        _queueBuilder
            .Setup(q => q.BuildQueueAsync(automation, _value, cts))
            .ReturnsAsync(Queue(async () =>
            {
                cts.Cancel();
                await Task.Delay(Timeout.Infinite, cts.Token);
            }));

        await Assert.ThrowsAsync<OperationCanceledException>(() => Create().ExecuteAsync(automation, _value, cts));
    }

    [TestMethod]
    public async Task ExecuteAsync_AutomationThatRunsItself_StopsAtTheCycle()
    {
        var automation = ActiveAutomation();
        var depth = 0;
        AutomationService? service = null;

        // The nested call goes through the real service; a runaway recursion fails the test instead of crashing it.
        var nested = new Mock<IAutomationService>();
        nested
            .Setup(s => s.ExecuteAsync(It.IsAny<Automation>(), It.IsAny<object>(), It.IsAny<CancellationTokenSource>()))
            .Returns((Automation a, object v, CancellationTokenSource c) =>
            {
                if (++depth > 50)
                    throw new InvalidOperationException("Nested automations recursed without a cycle check.");
                return service!.ExecuteAsync(a, v, c);
            });

        var builder = new ActionQueueBuilder(new SingleExecutorFactory(new AutomationActionExecutor()), nested.Object);
        service = new AutomationService(_manager.Object, _validator.Object, builder, Mock.Of<ILogger<AutomationService>>());
        automation.Actions.Add(new AutomationAction(automation.AutomationId) { Automation = automation });

        using var cts = new CancellationTokenSource();
        await service.ExecuteAsync(automation, _value, cts);

        Assert.IsLessThanOrEqualTo(1, depth, $"The automation ran itself {depth} times.");
    }
}
