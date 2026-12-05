using ISynergy.Framework.UI.WinUI.TrimSmokeTests;
using Microsoft.UI.Dispatching;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Runtime.InteropServices;

namespace ISynergy.Framework.UI.WinUI.Tests.Smoke;

/// <summary>
/// Runs the shared trim smoke scenarios on the JIT. The same scenario source runs fully trimmed in
/// ISynergy.Framework.UI.WinUI.TrimSmokeTests, so a scenario that passes here and fails there points at trimming.
/// </summary>
/// <remarks>
/// The MSTest host is an unpackaged, framework-dependent process without the Windows App Runtime. A scenario that touches
/// a WinUI type (a WinUI base class, a view, or the DI bootstrap, which references them) fails with
/// <c>REGDB_E_CLASSNOTREG</c> before it checks anything. Those scenarios are reported as not runnable in this host, with
/// the list, and the test ends <c>Inconclusive</c>. They are not counted as passed, and they are not skipped silently.
/// Any other failure fails the test. The trimmed app runs every scenario.
/// </remarks>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class TrimSmokeScenarioTests
{
    private const int RegDbClassNotRegistered = unchecked((int)0x80040154);

    [TestMethod]
    public async Task SharedScenarios_RunOnTheJit()
    {
        var scenarios = SmokeCatalog.All();
        var passed = new List<string>();
        var notRunnable = new List<string>();
        var failures = new List<string>();

        var controller = TryCreateDispatcher();
        try
        {
            foreach (var scenario in scenarios)
            {
                try
                {
                    if (scenario.RequiresUi)
                    {
                        if (controller is null)
                        {
                            notRunnable.Add($"{scenario.Name} (no dispatcher: WinUI cannot be activated in the test host)");
                            continue;
                        }

                        await RunOnDispatcherAsync(controller.DispatcherQueue, scenario.Run);
                    }
                    else
                    {
                        await scenario.Run();
                    }

                    passed.Add(scenario.Name);
                }
                catch (COMException exception) when (exception.HResult == RegDbClassNotRegistered)
                {
                    notRunnable.Add($"{scenario.Name} (WinUI cannot be activated in the test host)");
                }
                catch (Exception exception)
                {
                    failures.Add($"{scenario.Name} :: {exception.GetType().Name}: {exception.Message}");
                }
            }
        }
        finally
        {
            if (controller is not null)
                await controller.ShutdownQueueAsync();
        }

        Assert.AreEqual(0, failures.Count, Environment.NewLine + string.Join(Environment.NewLine, failures));
        Assert.IsTrue(passed.Count > 0, "No scenario ran on the JIT.");

        if (notRunnable.Count > 0)
        {
            Assert.Inconclusive(
                $"{passed.Count} of {scenarios.Count} scenarios passed on the JIT. {notRunnable.Count} cannot run in the MSTest host and run only in " +
                "the trimmed app: " + Environment.NewLine + string.Join(Environment.NewLine, notRunnable));
        }
    }

    private static DispatcherQueueController? TryCreateDispatcher()
    {
        try
        {
            return DispatcherQueueController.CreateOnDedicatedThread();
        }
        catch (COMException exception) when (exception.HResult == RegDbClassNotRegistered)
        {
            return null;
        }
    }

    private static Task<string> RunOnDispatcherAsync(DispatcherQueue dispatcher, Func<Task<string>> run)
    {
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queued = dispatcher.TryEnqueue(async () =>
        {
            try
            {
                completion.SetResult(await run());
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });

        return queued ? completion.Task : Task.FromException<string>(new InvalidOperationException("The dispatcher queue refused the scenario."));
    }
}
