using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using XamlApplication = Microsoft.UI.Xaml.Application;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Entry point of the trimmed WinUI smoke app. Command line: <c>--result &lt;path&gt;</c> (default: next to the
/// executable) and <c>--timeout-seconds &lt;n&gt;</c> (default 120).
/// </summary>
public static class Program
{
    private const int ExitPassed = 0;
    private const int ExitFailed = 1;
    private const int ExitTimedOut = 2;

    [STAThread]
    public static void Main(string[] args)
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

        XamlApplication.Start(initialization =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new TrimSmokeApp(resultPath, timeout, ExitPassed, ExitFailed, ExitTimedOut);
        });
    }
}
