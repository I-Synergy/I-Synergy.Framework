using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.UI.Maui.Settings;

/// <summary>
/// The round-trip settings service constructed with a <c>null</c> context array, as a caller that passes none can do.
/// </summary>
internal sealed class SettingsServiceWithNullContexts : PreferencesSettingsService<SmokeRoundTripSettings, SmokeGlobalSettings, SmokeRoamingSettings>
{
    public SettingsServiceWithNullContexts(IMessengerService messengerService, ILogger logger, IPreferences preferences)
        : base(messengerService, logger, preferences, (JsonSerializerContext[])null!)
    {
    }
}
