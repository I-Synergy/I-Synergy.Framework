using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using XamlApplication = Microsoft.UI.Xaml.Application;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Runs the shared scenarios on the UI thread once the app has launched, writes the result file and exits.
/// A watchdog timer ends the process with the timed-out code when the run does not finish in time, so a hang fails.
/// </summary>
public sealed partial class TrimSmokeApp : XamlApplication
{
    private readonly SmokeOutcome _outcome;
    private readonly TimeSpan _timeout;
    private Timer? _watchdog;

    /// <summary>
    /// Initializes the app. The Windows App SDK starts the application on the UI thread before this constructor runs.
    /// </summary>
    internal TrimSmokeApp(SmokeOutcome outcome, TimeSpan timeout)
    {
        _outcome = outcome;
        _timeout = timeout;

        UnhandledException += (_, e) =>
        {
            e.Handled = true;
            SmokeDiagnostics.LogException("Application.UnhandledException", e.Exception);
            _outcome.Fail($"unhandled XAML exception: {SmokeDiagnostics.Describe(e.Exception)}");
        };

        // Generated from App.xaml. It also makes the XAML compiler emit the type metadata that lets runtime XAML
        // resolve the library's own types (LanguageResource, View), which code-only apps cannot.
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // The scenarios open and close their own windows, and the app has no main window. With the default
        // (OnLastWindowClose) the first closed window ends the message loop as soon as the runner yields, so the
        // awaits that follow race with the shutdown. The run ends the process itself.
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;

        var dispatcher = DispatcherQueue.GetForCurrentThread();
        dispatcher.ShutdownStarting += (_, _) => SmokeDiagnostics.Log("DispatcherQueue.ShutdownStarting");

        _watchdog = new Timer(_ => _outcome.Finish($"Run: {SmokeBuild.Kind}{Environment.NewLine}TIMEOUT: no result after {_timeout.TotalSeconds:0} s{Environment.NewLine}RESULT: FAIL", SmokeOutcome.TimedOut), null, _timeout, Timeout.InfiniteTimeSpan);
        _ = RunAsync();
        SmokeDiagnostics.Log("OnLaunched returns");
    }

    private async Task RunAsync()
    {
        try
        {
            // OnLaunched runs on the UI thread, so the scenarios are already on the thread they need.
            var results = await SmokeRunner.RunAsync(SmokeCatalog.All().Select(Traced), run => run());
            var passed = SmokeReport.AllPassed(results);
            _watchdog?.Dispose();
            _outcome.Finish(SmokeReport.Format(results, SmokeBuild.Kind), passed ? SmokeOutcome.Passed : SmokeOutcome.Failed);
        }
        catch (Exception exception)
        {
            SmokeDiagnostics.LogException("Scenario run", exception);
            _outcome.Fail($"{SmokeDiagnostics.Describe(exception)}");
        }
    }

    private SmokeScenario Traced(SmokeScenario scenario) => scenario with
    {
        Run = async () =>
        {
            _outcome.ReportProgress($"running '{scenario.Name}'");
            try
            {
                var message = await scenario.Run();
                _outcome.ReportProgress($"passed '{scenario.Name}'");
                return message;
            }
            catch (Exception exception)
            {
                SmokeDiagnostics.LogException($"Scenario '{scenario.Name}'", exception);
                throw;
            }
        },
    };
}
