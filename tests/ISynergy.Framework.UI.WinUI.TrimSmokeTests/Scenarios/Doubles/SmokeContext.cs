using ISynergy.Framework.Core.Abstractions;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// Minimal <see cref="IContext"/> for the smoke scenarios. Every member is a plain value, so it is trim-safe.
/// </summary>
public sealed class SmokeContext : IContext
{
    /// <inheritdoc />
    public IProfile? Profile { get; set; }

    /// <inheritdoc />
    public TimeZoneInfo? TimeZone => TimeZoneInfo.Utc;

    /// <inheritdoc />
    public bool IsAuthenticated => false;

    /// <inheritdoc />
    public Dictionary<string, object> Properties { get; } = new();
}
