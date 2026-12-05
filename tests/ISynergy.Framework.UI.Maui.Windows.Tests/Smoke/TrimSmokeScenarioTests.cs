using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Maui.TrimSmokeTests;
using Microsoft.Maui;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.UI.Maui.Smoke;

/// <summary>
/// Runs the shared MAUI trim smoke scenarios on the JIT. The same scenario source runs fully trimmed in
/// ISynergy.Framework.UI.Maui.TrimSmokeTests, so a scenario that passes here and fails there points at trimming.
/// </summary>
/// <remarks>
/// Scenarios that need the running MAUI application are reported as not runnable in this host (the MSTest host has
/// no <c>IPlatformApplication.Current</c>). The test ends <c>Inconclusive</c> and lists them; they are never counted as
/// passed, and never skipped silently.
/// </remarks>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class TrimSmokeScenarioTests
{
    [TestMethod]
    public void SharedScenarios_RunOnTheJit()
    {
        var scenarios = SmokeCatalog.All();
        var passed = new List<string>();
        var notRunnable = new List<string>();
        var failures = new List<string>();

        foreach (var scenario in scenarios)
        {
            if (scenario.RequiresRunningApp && IPlatformApplication.Current is null)
            {
                notRunnable.Add($"{scenario.Name} (needs the running MAUI application; none in the MSTest host)");
                continue;
            }

            try
            {
                if (scenario.RequiresUi)
                {
                    string? message = null;
                    WinUiTestHost.Run(() => message = scenario.Run().GetAwaiter().GetResult());
                    passed.Add($"{scenario.Name} :: {message}");
                }
                else
                {
                    var message = scenario.Run().GetAwaiter().GetResult();
                    passed.Add($"{scenario.Name} :: {message}");
                }
            }
            catch (AssertInconclusiveException)
            {
                throw;
            }
            catch (Exception exception)
            {
                var detail = exception.ToString().ReplaceLineEndings(" | ");
                failures.Add($"{scenario.Name} :: {exception.GetType().Name}: {exception.Message} [{detail[..Math.Min(detail.Length, 900)]}]");
            }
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
}
