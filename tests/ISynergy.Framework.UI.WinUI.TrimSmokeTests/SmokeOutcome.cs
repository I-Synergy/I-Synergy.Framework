namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Owns the result file and the exit code of a run. The file says FAIL from the start, and the process exits with
/// <see cref="Passed"/> only after a passing report has been written: any other way out of the process is a failure.
/// </summary>
internal sealed class SmokeOutcome
{
    /// <summary>Exit code of a run in which every scenario passed.</summary>
    public const int Passed = 0;

    /// <summary>Exit code of a run that failed or ended early.</summary>
    public const int Failed = 1;

    /// <summary>Exit code of a run that did not finish within the timeout.</summary>
    public const int TimedOut = 2;

    private readonly string _resultPath;
    private readonly object _lock = new();
    private bool _finished;
    private volatile bool _passed;
    private volatile string _progress = "no scenario started";

    /// <summary>
    /// Writes the provisional result and makes sure that a process which ends without a passing report never exits 0.
    /// </summary>
    /// <param name="resultPath">The result file.</param>
    public SmokeOutcome(string resultPath)
    {
        _resultPath = resultPath;
        Environment.ExitCode = Failed;
        // Replaced by the final report. It stays when the process is ended without running any more of this code.
        File.WriteAllText(_resultPath, Report($"ERROR: the run did not finish; see {Path.GetFileName(_resultPath)}.log"));

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            if (!_passed && Environment.ExitCode == Passed)
                Environment.ExitCode = Failed;

            SmokeDiagnostics.Log($"ProcessExit: passed={_passed}, exit code {Environment.ExitCode}, {_progress}");
        };
    }

    /// <summary>
    /// Records what the run is doing, so that a report of an early end can say where it stopped.
    /// </summary>
    /// <param name="progress">The current step.</param>
    public void ReportProgress(string progress)
    {
        _progress = progress;
        SmokeDiagnostics.Log(progress);
    }

    /// <summary>
    /// Writes the final report and ends the process. Only the first call has an effect.
    /// </summary>
    /// <param name="report">The report.</param>
    /// <param name="exitCode">The exit code of the report.</param>
    public void Finish(string report, int exitCode)
    {
        if (!TryWrite(report, ref exitCode))
            return;

        Environment.Exit(exitCode);
    }

    /// <summary>
    /// Ends the run as failed and ends the process.
    /// </summary>
    /// <param name="reason">Why the run failed.</param>
    public void Fail(string reason) => Finish(FailureReport(reason), Failed);

    /// <summary>
    /// Writes a failure report when the run has not finished yet and returns the exit code for <c>Main</c>.
    /// </summary>
    /// <param name="reason">Why the run ended.</param>
    public int EndWithoutResult(string reason)
    {
        var exitCode = Failed;
        TryWrite(FailureReport(reason), ref exitCode);
        return _passed ? Passed : Failed;
    }

    private string FailureReport(string reason) => Report($"ERROR: {reason} ({_progress})");

    private static string Report(string line) =>
        $"Run: {SmokeBuild.Kind}{Environment.NewLine}{line}{Environment.NewLine}RESULT: FAIL{Environment.NewLine}";

    private bool TryWrite(string report, ref int exitCode)
    {
        lock (_lock)
        {
            if (_finished)
                return false;

            _finished = true;

            try
            {
                File.WriteAllText(_resultPath, report);
                _passed = exitCode == Passed;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                SmokeDiagnostics.LogException("Writing the result file", exception);
                exitCode = Failed;
            }

            Environment.ExitCode = exitCode;
            SmokeDiagnostics.Log($"result (exit code {exitCode}):{Environment.NewLine}{report}");
            Console.WriteLine(report);
            return true;
        }
    }
}
