using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using Sample.Models;

namespace Sample.Services;

/// <summary>
/// The sample's settings service. The framework's <see cref="PreferencesSettingsService{TLocalSettings, TGlobalSettings}"/>
/// stores the settings; the sample only names its settings types. The sample's types need no JSON context of their own.
/// </summary>
public class SettingsService : PreferencesSettingsService<LocalSettings, GlobalSettings>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsService"/> class.
    /// </summary>
    public SettingsService(IMessengerService messengerService, ILogger<SettingsService> logger, IPreferences preferences)
        : base(messengerService, logger, preferences)
    {
    }

    /// <inheritdoc />
    protected override IRoamingSettings CreateRoamingSettings() => new RoamingSettings();
}
