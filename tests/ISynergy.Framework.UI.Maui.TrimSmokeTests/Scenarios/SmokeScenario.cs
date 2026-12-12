namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// A named check shared by the trimmed smoke app and the JIT test project.
/// </summary>
/// <param name="Name">The name that is written to the result file.</param>
/// <param name="RequiresUi">True when <see cref="Run"/> creates or touches MAUI controls and must run on the UI thread.</param>
/// <param name="Run">Runs the check. Returns a message with the observed values; throws when the check fails.</param>
/// <param name="RequiresRunningApp">
/// True when the check needs the running MAUI application (<c>IPlatformApplication.Current</c>). The MSTest host has none,
/// so the JIT run reports such a scenario as not runnable there instead of passing it.
/// </param>
public sealed record SmokeScenario(string Name, bool RequiresUi, Func<Task<string>> Run, bool RequiresRunningApp = false);
