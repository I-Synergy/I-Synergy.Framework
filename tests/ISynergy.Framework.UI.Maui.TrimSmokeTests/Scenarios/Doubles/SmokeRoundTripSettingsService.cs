using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// The derived settings service the round-trip scenarios use. It supplies the application's own context for
/// <see cref="SmokeAppInfo"/>; every other type is covered by the framework.
/// </summary>
public sealed class SmokeRoundTripSettingsService : PreferencesSettingsService<SmokeRoundTripSettings, SmokeGlobalSettings, SmokeRoamingSettings>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SmokeRoundTripSettingsService"/> class.
    /// </summary>
    public SmokeRoundTripSettingsService(IMessengerService messengerService, ILogger logger, IPreferences preferences)
        : base(messengerService, logger, preferences, SmokeAppJsonContext.Default)
    {
    }
}
