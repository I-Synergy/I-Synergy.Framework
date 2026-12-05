using ISynergy.Framework.Core.Abstractions.Base;
using System.ComponentModel;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// In-memory <see cref="IGlobalSettings"/> for the smoke scenarios. Plain properties; no change notifications are raised.
/// </summary>
public sealed class SmokeGlobalSettings : IGlobalSettings
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public bool IsFirstRun { get; set; }

    /// <inheritdoc />
    public int Decimals { get; set; } = 2;

    /// <inheritdoc />
    public int CurrencyId { get; set; }

    /// <inheritdoc />
    public string CurrencyName { get; set; } = string.Empty;

    /// <inheritdoc />
    public string CurrencySymbol { get; set; } = string.Empty;
}
