namespace ISynergy.Framework.TrimSmokeTests;

/// <summary>
/// Collects the failures reported by the trim smoke checks. The checks write into this object, and the
/// exit code is read from it, so the outcome is held in state that is updated across the local functions.
/// </summary>
internal sealed class SmokeResults
{
    public List<string> Failures { get; } = [];
}
