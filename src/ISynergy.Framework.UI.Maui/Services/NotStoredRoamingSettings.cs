using ISynergy.Framework.Core.Abstractions.Base;
using System.ComponentModel;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// The default roaming settings object of <see cref="PreferencesSettingsService{TLocalSettings, TGlobalSettings}"/>.
/// Roaming settings are not stored by that service, so this object holds no values and raises no change notification.
/// </summary>
internal sealed class NotStoredRoamingSettings : IRoamingSettings
{
    private PropertyChangedEventHandler? _propertyChanged;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged
    {
        add => _propertyChanged += value;
        remove => _propertyChanged -= value;
    }
}
