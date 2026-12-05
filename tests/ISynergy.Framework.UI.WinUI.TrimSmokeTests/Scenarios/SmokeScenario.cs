namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// A named check shared by the trimmed smoke app and the JIT test project.
/// </summary>
/// <param name="Name">The name that is written to the result file.</param>
/// <param name="RequiresUi">True when <see cref="Run"/> creates or touches XAML and must run on the UI thread.</param>
/// <param name="Run">
/// Runs the check. Returns a message with the observed values; throws when the check fails.
/// </param>
public sealed record SmokeScenario(string Name, bool RequiresUi, Func<Task<string>> Run);
