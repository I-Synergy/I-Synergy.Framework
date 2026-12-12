using ISynergy.Framework.Core.Abstractions.Base;
using System.ComponentModel;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// <see cref="IRoamingSettings"/> for the smoke scenarios. The interface has no members beyond change notification.
/// </summary>
public sealed class SmokeRoamingSettings : IRoamingSettings
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged
    {
        add { }
        remove { }
    }
}
