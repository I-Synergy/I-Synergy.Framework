using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using Microsoft.UI.Xaml;
using XamlApplication = Microsoft.UI.Xaml.Application;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Runs the shared scenarios on the UI thread once the app has launched, writes the result file and exits.
/// A watchdog timer ends the process with the timed-out code when the run does not finish in time, so a hang fails.
/// </summary>
public sealed partial class TrimSmokeApp : XamlApplication
{
    private readonly string _resultPath;
    private readonly TimeSpan _timeout;
    private readonly int _exitPassed;
    private readonly int _exitFailed;
    private readonly int _exitTimedOut;
    private readonly object _finishLock = new();
    private bool _finished;
    private Timer? _watchdog;

    /// <summary>
    /// Initializes the app. The Windows App SDK starts the application on the UI thread before this constructor runs.
    /// </summary>
    public TrimSmokeApp(string resultPath, TimeSpan timeout, int exitPassed, int exitFailed, int exitTimedOut)
    {
        // Generated from App.xaml. It also makes the XAML compiler emit the type metadata that lets runtime XAML
        // resolve the library's own types (LanguageResource, View), which code-only apps cannot.
        InitializeComponent();
        _resultPath = resultPath;
        _timeout = timeout;
        _exitPassed = exitPassed;
        _exitFailed = exitFailed;
        _exitTimedOut = exitTimedOut;
    }

    /// <inheritdoc />
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _watchdog = new Timer(_ => Finish($"Run: {SmokeBuild.Kind}{Environment.NewLine}TIMEOUT: no result after {_timeout.TotalSeconds:0} s{Environment.NewLine}RESULT: FAIL", _exitTimedOut), null, _timeout, Timeout.InfiniteTimeSpan);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            // OnLaunched runs on the UI thread, so the scenarios are already on the thread they need.
            var results = await SmokeRunner.RunAsync(SmokeCatalog.All(), run => run());
            var passed = SmokeReport.AllPassed(results);
            Finish(SmokeReport.Format(results, SmokeBuild.Kind), passed ? _exitPassed : _exitFailed);
        }
        catch (Exception exception)
        {
            Finish($"Run: {SmokeBuild.Kind}{Environment.NewLine}ERROR: {exception.GetType().Name}: {exception.Message}{Environment.NewLine}RESULT: FAIL", _exitFailed);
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
            // The exit code still reports the result; the file is the diagnostic copy.
        }

        Console.WriteLine(report);
        Environment.Exit(exitCode);
    }
}
