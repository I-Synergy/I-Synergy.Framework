using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Storage;
using System.Diagnostics;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// The trimmed smoke application. Once its window exists it runs every shared scenario on the UI thread, writes the
/// result to a file and logs it to the console and the debug output. On Windows the process exits with the result
/// code (0 passed, 1 failed, 2 timed out). On the mobile and Apple heads the process keeps running after the log line,
/// because an app cannot report an exit code there; read the result from the log.
/// </summary>
public sealed partial class TrimSmokeApp : Microsoft.Maui.Controls.Application
{
    private const int ExitPassed = 0;
    private const int ExitFailed = 1;
    private const int ExitTimedOut = 2;
    private const string ResultFileName = "trim-smoke-result.txt";

    private readonly object _finishLock = new();
    private readonly string _resultPath;
    private readonly TimeSpan _timeout;
    private bool _finished;
    private System.Threading.Timer? _watchdog;

    /// <summary>
    /// Reads the optional <c>--result</c> and <c>--timeout-seconds</c> arguments.
    /// </summary>
    public TrimSmokeApp()
    {
        var resultPath = DefaultResultPath();
        var timeoutSeconds = 120;

        var args = Environment.GetCommandLineArgs();
        for (var index = 0; index < args.Length - 1; index++)
        {
            if (args[index] == "--result")
                resultPath = Path.GetFullPath(args[index + 1]);
            else if (args[index] == "--timeout-seconds" && int.TryParse(args[index + 1], out var seconds) && seconds > 0)
                timeoutSeconds = seconds;
        }

        _resultPath = resultPath;
        _timeout = TimeSpan.FromSeconds(timeoutSeconds);
    }

    /// <inheritdoc />
    protected override Microsoft.Maui.Controls.Window CreateWindow(IActivationState? activationState)
    {
        var window = new Microsoft.Maui.Controls.Window(new ContentPage { Title = "Trim smoke" });
        window.Dispatcher.Dispatch(() =>
        {
            _watchdog = new System.Threading.Timer(
                _ => Finish($"Run: {SmokeBuild.Kind} {DeviceInfo.Platform}{Environment.NewLine}TIMEOUT: no result after {_timeout.TotalSeconds:0} s{Environment.NewLine}RESULT: FAIL", ExitTimedOut),
                null,
                _timeout,
                System.Threading.Timeout.InfiniteTimeSpan);

            _ = RunAsync();
        });

        return window;
    }

    private async Task RunAsync()
    {
        try
        {
            // The window is created on the UI thread, so every scenario already runs where it must.
            var results = await SmokeRunner.RunAsync(SmokeCatalog.All(), run => run());
            Finish(SmokeReport.Format(results, $"{SmokeBuild.Kind} {DeviceInfo.Platform}"), SmokeReport.AllPassed(results) ? ExitPassed : ExitFailed);
        }
        catch (Exception exception)
        {
            Finish($"Run: {SmokeBuild.Kind} {DeviceInfo.Platform}{Environment.NewLine}ERROR: {exception.GetType().Name}: {exception.Message}{Environment.NewLine}RESULT: FAIL", ExitFailed);
        }
    }

    private void Finish(string report, int exitCode)
    {
        lock (_finishLock)
        {
            if (_finished)
                return;

            _finished = true;
        }

        _watchdog?.Dispose();

        try
        {
            File.WriteAllText(_resultPath, report);
        }
        catch (IOException)
        {
            // The log line still carries the result; the file is the diagnostic copy.
        }

        Console.WriteLine(report);
        Debug.WriteLine(report);

#if WINDOWS
        Environment.Exit(exitCode);
#endif
    }

    private static string DefaultResultPath()
    {
#if WINDOWS
        return Path.Combine(AppContext.BaseDirectory, ResultFileName);
#else
        return Path.Combine(FileSystem.AppDataDirectory, ResultFileName);
#endif
    }
}
