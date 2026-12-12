using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Enumerations;
using System.ComponentModel;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// Local settings with one property of every type the preferences settings service persists: the primitives, enums and
/// lists as JSON, nullable forms, and an application-supplied type that only its own JSON context can read.
/// </summary>
public sealed class SmokeRoundTripSettings : ILocalSettings
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public string Language { get; set; } = "en-US";

    /// <inheritdoc />
    public bool IsFullscreen { get; set; }

    /// <inheritdoc />
    public string Color { get; set; } = "#0078D4";

    /// <inheritdoc />
    public Themes Theme { get; set; }

    /// <inheritdoc />
    public bool IsLightThemeEnabled => Theme == Themes.Light;

    /// <inheritdoc />
    public bool IsAdvanced { get; set; }

    /// <inheritdoc />
    public bool ShowConsole { get; set; }

    /// <inheritdoc />
    public int MigrationVersion { get; set; }

    /// <summary>Gets or sets an optional string.</summary>
    public string? RefreshToken { get; set; }

    /// <summary>Gets or sets a long integer.</summary>
    public long Counter { get; set; }

    /// <summary>Gets or sets a double.</summary>
    public double Ratio { get; set; }

    /// <summary>Gets or sets a float.</summary>
    public float Scale { get; set; }

    /// <summary>Gets or sets a date and time.</summary>
    public DateTime Created { get; set; }

    /// <summary>Gets or sets a date and time with offset.</summary>
    public DateTimeOffset Stamp { get; set; }

    /// <summary>Gets or sets a nullable integer.</summary>
    public int? Limit { get; set; }

    /// <summary>Gets or sets a nullable boolean.</summary>
    public bool? Flag { get; set; }

    /// <summary>Gets or sets a nullable long integer.</summary>
    public long? LongLimit { get; set; }

    /// <summary>Gets or sets a nullable double.</summary>
    public double? Weight { get; set; }

    /// <summary>Gets or sets a nullable float.</summary>
    public float? Zoom { get; set; }

    /// <summary>Gets or sets a nullable date and time.</summary>
    public DateTime? LastSeen { get; set; }

    /// <summary>Gets or sets a nullable date and time with offset.</summary>
    public DateTimeOffset? LastSeenOffset { get; set; }

    /// <summary>Gets or sets a nullable enum, stored as JSON.</summary>
    public Themes? OptionalTheme { get; set; }

    /// <summary>Gets or sets a list of strings, stored as JSON.</summary>
    public List<string> Users { get; set; } = [];

    /// <summary>Gets or sets an application-supplied type, stored as JSON through the application's context.</summary>
    public SmokeAppInfo? AppInfo { get; set; }
}
