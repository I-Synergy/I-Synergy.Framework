using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Sample.ViewModels;
using System.Text;

namespace Sample.Diagnostics;

/// <summary>
/// Opt-in startup diagnostics for verifying a (trimmed) WinUI build from its log file, without UI automation.
/// </summary>
/// <remarks>
/// Set the environment variable <c>SAMPLE_DIAGNOSTIC_LOG</c> to a file path. The app then appends timestamped lines for
/// its milestones, for unhandled and unobserved exceptions, for first-chance exceptions (capped), and for the outcome of
/// opening each page. Without the variable nothing is logged and no page is opened.
/// </remarks>
public static class StartupDiagnostics
{
    /// <summary>
    /// The environment variable that names the log file.
    /// </summary>
    public const string LogFileVariable = "SAMPLE_DIAGNOSTIC_LOG";

    /// <summary>
    /// The environment variable that holds how long each page stays open, in milliseconds (default 0), so that a
    /// screenshot can be taken while it is shown.
    /// </summary>
    public const string PageDelayVariable = "SAMPLE_DIAGNOSTIC_PAGE_DELAY_MS";

    /// <summary>
    /// The environment variable that names pages the walk leaves out, as a comma separated list of view model names.
    /// By default every page is opened. Each page left out is logged.
    /// </summary>
    public const string SkipPagesVariable = "SAMPLE_DIAGNOSTIC_SKIP_PAGES";

    private const int MaxFirstChanceEvents = 500;

    private static readonly object _gate = new();
    private static string? _logPath;
    private static int _firstChanceCount;
    private static int _pageDelayMs;

    /// <summary>
    /// Gets a value indicating whether the diagnostics were enabled by <see cref="LogFileVariable"/>.
    /// </summary>
    public static bool IsEnabled => _logPath is not null;

    /// <summary>
    /// Starts logging when <see cref="LogFileVariable"/> names a file. Call once, as early as possible.
    /// </summary>
    public static void Enable()
    {
        var path = Environment.GetEnvironmentVariable(LogFileVariable);

        if (string.IsNullOrWhiteSpace(path))
            return;

        _logPath = path;
        _pageDelayMs = int.TryParse(Environment.GetEnvironmentVariable(PageDelayVariable), out var delay) && delay > 0 ? delay : 0;

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Write("UNHANDLED", e.ExceptionObject.ToString() ?? "(no exception object)");

        TaskScheduler.UnobservedTaskException += (_, e) =>
            Write("UNOBSERVED", e.Exception.ToString());

        AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
        {
            if (Interlocked.Increment(ref _firstChanceCount) <= MaxFirstChanceEvents)
                Write("FIRST-CHANCE", $"{e.Exception.GetType().FullName}: {e.Exception.Message} @ {ThrowSite(8)}");
        };

        Write("START", $"process {Environment.ProcessId}, log {path}");
    }

    /// <summary>
    /// Writes a milestone line when logging is enabled.
    /// </summary>
    /// <param name="name">The milestone name.</param>
    public static void Milestone(string name) => Write("MILESTONE", name);

    /// <summary>
    /// Opens the settings blade and closes it while its view is still loading, then reopens it and closes it
    /// normally. A blade closed during its load must not be shown afterwards, and the owner must hold no blade
    /// once both opens are closed. Every count is logged for the run to check.
    /// </summary>
    public static async Task OpenBladeCloseAndReopenAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            return;

        try
        {
            var blades = services.GetRequiredService<IBladeService>();
            var host = services.GetRequiredService<BladeHostViewModel>();
            var closedCallbacks = 0;

            // Closed right after the open starts, while the blade view is still loading (the open runs up to
            // its load wait synchronously, so the view model is captured before that wait).
            SettingsViewModel? closingBlade = null;
            var closingOpen = blades.OpenBladeAsync<SettingsViewModel, object>(
                host,
                null,
                closedEventHandler: () => { closedCallbacks++; return Task.CompletedTask; },
                initialization: vm => closingBlade = vm);
            closingBlade?.OnClosed(EventArgs.Empty);
            await closingOpen;
            Write("BLADE CLOSED DURING LOAD", $"owner blades={host.Blades?.Count ?? 0}, close callbacks={closedCallbacks}");

            // Reopen normally, then close it.
            SettingsViewModel? reopenedBlade = null;
            await blades.OpenBladeAsync<SettingsViewModel, object>(
                host,
                null,
                closedEventHandler: () => { closedCallbacks++; return Task.CompletedTask; },
                initialization: vm => reopenedBlade = vm);
            var shownAfterReopen = host.Blades?.Count ?? 0;
            reopenedBlade?.OnClosed(EventArgs.Empty);
            Write("BLADE REOPENED", $"shown after reopen={shownAfterReopen}, owner blades after close={host.Blades?.Count ?? 0}, close callbacks={closedCallbacks}");
        }
        catch (Exception ex)
        {
            Write("BLADE CHECK FAILED", ex.ToString());
        }
    }

    /// <summary>
    /// Opens each page of the shell through the navigation service and logs whether it opened without an exception.
    /// Every page is left again before the next one. Does nothing unless logging is enabled.
    /// </summary>
    /// <param name="navigation">The navigation service of the running app.</param>
    /// <param name="services">The service provider of the running app, used to open the settings blade.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    public static async Task NavigateEachPageAsync(INavigationService navigation, IServiceProvider services, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            return;

        await BindingDiagnostics.InspectNavigationMenuAsync(cancellationToken);

        var pages = new (string Name, Func<Task> Open)[]
        {
            (nameof(InfoViewModel), () => navigation.NavigateAsync<InfoViewModel>()),
            (nameof(SlideShowViewModel), () => navigation.NavigateAsync<SlideShowViewModel>()),
            (nameof(ConvertersViewModel), () => navigation.NavigateAsync<ConvertersViewModel>()),
            (nameof(SelectionTestViewModel), () => navigation.NavigateAsync<SelectionTestViewModel>()),
            (nameof(TestItemsListViewModel), () => navigation.NavigateAsync<TestItemsListViewModel>()),
            (nameof(ValidationViewModel), () => navigation.NavigateAsync<ValidationViewModel>()),
            (nameof(ChartsViewModel), () => navigation.NavigateAsync<ChartsViewModel>()),
            (nameof(TreeNodeViewModel), () => navigation.NavigateAsync<TreeNodeViewModel>()),
            (nameof(DetailsViewModel), () => navigation.NavigateAsync<DetailsViewModel>()),
        };

        var skipped = (Environment.GetEnvironmentVariable(SkipPagesVariable) ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var page in pages.Where(page => skipped.Contains(page.Name)))
            Write("PAGE SKIPPED", page.Name);

        pages = pages.Where(page => !skipped.Contains(page.Name)).ToArray();

        var failures = 0;

        // Every page is opened twice: the second open exercises reuse of a singleton view and
        // re-creation of a scoped view model after its scope was disposed on the first back navigation.
        var openings = pages.SelectMany(page => new[] { (page.Name, page.Open, Pass: 1), (page.Name, page.Open, Pass: 2) });

        foreach (var (name, open, pass) in openings)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await open();
                Write("PAGE OK", $"{name} (open {pass}/2)");
                await BindingDiagnostics.InspectAsync(name, cancellationToken);

                if (_pageDelayMs > 0)
                    await Task.Delay(_pageDelayMs, cancellationToken);
            }
            catch (Exception ex)
            {
                failures++;
                Write("PAGE FAILED", $"{name} (open {pass}/2): {ex}");
            }

            try
            {
                while (navigation.CanGoBack)
                    await navigation.GoBackAsync();
            }
            catch (Exception ex)
            {
                failures++;
                Write("PAGE CLOSE FAILED", $"{name}: {ex}");
                return;
            }
        }

        Write("PAGES DONE", $"{pages.Length} pages, each opened twice, {failures} failures");

        await OpenBladeCloseAndReopenAsync(services, cancellationToken);

        // The settings blade is opened the way the shell opens it (ShellViewModel.OpenSettingsBladeAsync), on the
        // shell-level blade host.
        try
        {
            var bladeService = services.GetRequiredService<IBladeService>();
            await bladeService.OpenBladeAsync<SettingsViewModel, object>(
                services.GetRequiredService<BladeHostViewModel>(),
                _ => Task.CompletedTask,
                () => Task.CompletedTask);
            Write("BLADE OK", nameof(SettingsViewModel));
            await BindingDiagnostics.InspectAsync(nameof(SettingsViewModel), cancellationToken);

            if (_pageDelayMs > 0)
                await Task.Delay(_pageDelayMs, cancellationToken);
        }
        catch (Exception ex)
        {
            Write("BLADE FAILED", $"{nameof(SettingsViewModel)}: {ex}");
        }

        await BindingDiagnostics.InspectRemainingViewsAsync(navigation, services, cancellationToken);
    }

    /// <summary>
    /// The frames of the thread that is throwing. First-chance handlers run on that thread, so the current stack
    /// shows the code that threw, while an exception's own trace only starts at the throw.
    /// </summary>
    private static string ThrowSite(int count)
    {
        var lines = Environment.StackTrace
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        // Skip this method and the first-chance handler itself.
        return string.Join(" < ", lines.Skip(3).Take(count));
    }

    internal static void Write(string kind, string text)
    {
        var path = _logPath;

        if (path is null)
            return;

        var line = new StringBuilder()
            .Append(DateTimeOffset.Now.ToString("HH:mm:ss.fff"))
            .Append(' ').Append(kind).Append(": ")
            .Append(text.Replace(Environment.NewLine, " | "))
            .Append(Environment.NewLine)
            .ToString();

        try
        {
            lock (_gate)
                File.AppendAllText(path, line);
        }
        catch (IOException)
        {
            // The log is best effort: a locked or unwritable file must not change the app's behaviour.
        }
    }
}
