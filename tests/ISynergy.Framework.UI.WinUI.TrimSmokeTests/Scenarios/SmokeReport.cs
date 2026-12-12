using System.Text;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Formats scenario results as the text written to the result file.
/// </summary>
public static class SmokeReport
{
    /// <summary>
    /// Returns true when every result passed and there is at least one result.
    /// </summary>
    /// <param name="results">The results to check.</param>
    public static bool AllPassed(IReadOnlyCollection<SmokeResult> results) =>
        results.Count > 0 && results.All(result => result.Passed);

    /// <summary>
    /// Formats one line per scenario followed by a summary line.
    /// </summary>
    /// <param name="results">The results to format.</param>
    /// <param name="label">A label naming the run, for example "trimmed" or "jit".</param>
    public static string Format(IReadOnlyCollection<SmokeResult> results, string label)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Run: {label}");

        foreach (var result in results)
            builder.AppendLine($"{(result.Passed ? "PASS" : "FAIL")}  {result.Name} :: {result.Message}");

        var passed = results.Count(result => result.Passed);
        builder.AppendLine($"Summary: {passed}/{results.Count} passed");
        builder.AppendLine(AllPassed(results) ? "RESULT: PASS" : "RESULT: FAIL");
        return builder.ToString();
    }
}
