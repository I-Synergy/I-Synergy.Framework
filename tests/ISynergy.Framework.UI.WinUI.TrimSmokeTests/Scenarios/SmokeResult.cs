namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// The outcome of one <see cref="SmokeScenario"/>.
/// </summary>
/// <param name="Name">The scenario name.</param>
/// <param name="Passed">True when the scenario completed and its assertions held.</param>
/// <param name="Message">The observed values when it passed, or the failure when it did not.</param>
public sealed record SmokeResult(string Name, bool Passed, string Message);
