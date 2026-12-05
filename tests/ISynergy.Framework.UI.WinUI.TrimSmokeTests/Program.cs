using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using XamlApplication = Microsoft.UI.Xaml.Application;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Entry point of the trimmed WinUI smoke app. Command line: <c>--result &lt;path&gt;</c> (default: next to the
/// executable) and <c>--timeout-seconds &lt;n&gt;</c> (default 120). A diagnostic log is written to
/// <c>&lt;result&gt;.log</c>.
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var resultPath = Path.Combine(AppContext.BaseDirectory, "trim-smoke-result.txt");
        var timeoutSeconds = 120;

        for (var index = 0; index < args.Length - 1; index++)
        {
            if (args[index] == "--result")
                resultPath = Path.GetFullPath(args[index + 1]);
            else if (args[index] == "--timeout-seconds" && int.TryParse(args[index + 1], out var seconds) && seconds > 0)
                timeoutSeconds = seconds;
        }

        var timeout = TimeSpan.FromSeconds(timeoutSeconds);

        SmokeDiagnostics.Start(resultPath);
        var outcome = new SmokeOutcome(resultPath);

        try
        {
            XamlApplication.Start(initialization =>
            {
                var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                _ = new TrimSmokeApp(outcome, timeout);
            });
        }
        catch (Exception exception)
        {
            SmokeDiagnostics.LogException("Application.Start", exception);
            return outcome.EndWithoutResult($"Application.Start threw {SmokeDiagnostics.Describe(exception)}");
        }

        // A finished run ends the process itself, so returning from the message loop means the run was cut short.
        SmokeDiagnostics.Log("Application.Start returned");
        return outcome.EndWithoutResult("the message loop ended before the run finished");
    }
}
