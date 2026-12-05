namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Runs <see cref="SmokeScenario"/> instances one after another and records each outcome.
/// </summary>
public static class SmokeRunner
{
    /// <summary>
    /// Runs every scenario. A scenario that throws is recorded as failed and the run continues.
    /// </summary>
    /// <param name="scenarios">The scenarios to run, in order.</param>
    /// <param name="runOnUi">Runs a scenario body on the UI thread and returns its message.</param>
    /// <param name="cancellationToken">Cancels the run between scenarios.</param>
    /// <returns>One result per scenario, in the same order.</returns>
    public static async Task<IReadOnlyList<SmokeResult>> RunAsync(
        IEnumerable<SmokeScenario> scenarios,
        Func<Func<Task<string>>, Task<string>> runOnUi,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(runOnUi);

        var results = new List<SmokeResult>();
        foreach (var scenario in scenarios)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var message = scenario.RequiresUi
                    ? await runOnUi(scenario.Run).ConfigureAwait(true)
                    : await scenario.Run().ConfigureAwait(true);

                results.Add(new SmokeResult(scenario.Name, true, message));
            }
            catch (Exception exception)
            {
                results.Add(new SmokeResult(scenario.Name, false, Describe(exception)));
            }
        }

        return results;
    }

    /// <summary>
    /// Describes an exception and its inner exceptions, so a failure inside a XAML load shows the real cause.
    /// </summary>
    private static string Describe(Exception exception)
    {
        var parts = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
            parts.Add($"{current.GetType().Name} (0x{current.HResult:X8}): {current.Message}");

        var text = string.Join(" <- ", parts);
        var detail = exception.ToString().ReplaceLineEndings(" | ");
        return $"{text} [{detail[..Math.Min(detail.Length, 700)]}]";
    }
}
