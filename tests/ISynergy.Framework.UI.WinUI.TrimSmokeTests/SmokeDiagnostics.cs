using System.Diagnostics;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Writes the diagnostic log of a run next to the result file (<c>&lt;result&gt;.log</c>). Every line is flushed to disk
/// before the call returns, so it survives a process that ends right afterwards.
/// </summary>
internal static class SmokeDiagnostics
{
    private static readonly object Lock = new();
    private static readonly Stopwatch Elapsed = Stopwatch.StartNew();
    private static string? _path;

    [ThreadStatic]
    private static bool _recordingFirstChance;

    /// <summary>
    /// Opens the log and records exceptions: every one when it is first thrown, and again those that nothing handles.
    /// </summary>
    /// <param name="resultPath">The result file of this run.</param>
    public static void Start(string resultPath)
    {
        _path = resultPath + ".log";

        // An exception that ends the process from a thread-pool thread may not reach the unhandled-exception event
        // before the process is gone (seen in the Native AOT build), so each one is also recorded when it is thrown.
        AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
        {
            if (_recordingFirstChance)
                return;

            _recordingFirstChance = true;
            try
            {
                Log($"first chance: {Describe(e.Exception)}");
            }
            finally
            {
                _recordingFirstChance = false;
            }
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception exception)
                LogException($"AppDomain.UnhandledException (terminating: {e.IsTerminating})", exception);
            else
                Log($"AppDomain.UnhandledException (terminating: {e.IsTerminating}): {e.ExceptionObject}");
        };
        TaskScheduler.UnobservedTaskException += (_, e) => LogException("TaskScheduler.UnobservedTaskException", e.Exception);

        Log($"started: {SmokeBuild.Kind}, process {Environment.ProcessId}");
    }

    /// <summary>
    /// Appends one entry and flushes it to disk.
    /// </summary>
    /// <param name="message">The entry.</param>
    public static void Log(string message)
    {
        var line = $"{Elapsed.Elapsed.TotalMilliseconds,8:F1} ms [thread {Environment.CurrentManagedThreadId}] {message}";

        lock (Lock)
        {
            if (_path is null)
                return;

            try
            {
                using var stream = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.Read);
                using var writer = new StreamWriter(stream);
                writer.WriteLine(line);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The log is only a diagnostic; the result file and the exit code decide the run.
                Console.Error.WriteLine($"{line} (log not written: {exception.Message})");
            }
        }
    }

    /// <summary>
    /// Records an exception with its type, HResult, message, stack and inner exceptions.
    /// </summary>
    /// <param name="source">Where the exception was caught.</param>
    /// <param name="exception">The exception.</param>
    public static void LogException(string source, Exception exception)
    {
        Log($"{source}: {Describe(exception)}{Environment.NewLine}{exception}");
        Console.Error.WriteLine($"{source}: {exception}");
    }

    /// <summary>
    /// Returns type, HResult and message of an exception on one line.
    /// </summary>
    /// <param name="exception">The exception.</param>
    public static string Describe(Exception exception) =>
        $"{exception.GetType().FullName} (0x{exception.HResult:X8}): {exception.Message.ReplaceLineEndings(" ")}";
}
