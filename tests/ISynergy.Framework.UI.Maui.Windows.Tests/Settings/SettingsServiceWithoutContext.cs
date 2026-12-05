using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;

namespace ISynergy.Framework.UI.Maui.Settings;

/// <summary>
/// The round-trip settings service without the application's context, so <see cref="SmokeAppInfo"/> has no metadata.
/// </summary>
internal sealed class SettingsServiceWithoutContext : PreferencesSettingsService<SmokeRoundTripSettings, SmokeGlobalSettings, SmokeRoamingSettings>
{
    public SettingsServiceWithoutContext(IMessengerService messengerService, ILogger logger, IPreferences preferences)
        : base(messengerService, logger, preferences)
    {
    }
}
