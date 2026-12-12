using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Enumerations;
using System.ComponentModel;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// In-memory <see cref="ILocalSettings"/> for the smoke scenarios. Plain properties; no change notifications are raised.
/// </summary>
public sealed class SmokeLocalSettings : ILocalSettings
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
    public bool IsLightThemeEnabled => true;

    /// <inheritdoc />
    public bool IsAdvanced { get; set; }

    /// <inheritdoc />
    public bool ShowConsole { get; set; }

    /// <inheritdoc />
    public int MigrationVersion { get; set; }
}
