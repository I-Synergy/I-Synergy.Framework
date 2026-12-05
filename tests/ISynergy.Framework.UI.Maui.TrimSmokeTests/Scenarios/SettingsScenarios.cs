using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Storage;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Scenarios for the preferences settings service: every supported type is saved and read back through the framework's
/// source-generated metadata, and an application type is read through the application's own context.
/// </summary>
public static class SettingsScenarios
{
    /// <summary>
    /// Returns the settings scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Settings: every supported type round-trips through the preferences settings service (trimmed metadata)", false, RoundTripAsync);
    }

    private static Task<string> RoundTripAsync()
    {
        // One in-memory store is shared by both services, so the second service reads what the first one saved.
        IPreferences store = new SmokePreferencesStore();
        var saved = new SmokeRoundTripSettingsService(new SmokeMessengerService(), NullLogger.Instance, store);

        var moment = new DateTime(2026, 12, 4, 9, 30, 0, DateTimeKind.Unspecified);
        var offsetMoment = new DateTimeOffset(2026, 12, 4, 9, 30, 0, TimeSpan.FromHours(1));

        var values = saved.LocalSettings;
        values.Language = "nl-NL";
        values.IsFullscreen = true;
        values.Theme = Themes.Light;
        values.IsAdvanced = true;
        values.ShowConsole = true;
        values.MigrationVersion = 7;
        values.RefreshToken = "token";
        values.Counter = 1234567890123L;
        values.Ratio = 2.5d;
        values.Scale = 1.25f;
        values.Created = moment;
        values.Stamp = offsetMoment;
        values.Limit = 42;
        values.Flag = false;
        values.LongLimit = 99L;
        values.Weight = 0.5d;
        values.Zoom = 3.5f;
        values.LastSeen = moment;
        values.LastSeenOffset = offsetMoment;
        values.OptionalTheme = Themes.Dark;
        values.Users = ["ada", "grace"];
        values.AppInfo = new SmokeAppInfo { Name = "Sample", Level = 3 };

        SmokeAssert.True(saved.SaveLocalSettings(), "SaveLocalSettings must succeed for every supported type");

        // The representation is the one the sample wrote before the service moved into the framework.
        SmokeAssert.Equal<string?>("1", store.Get<string?>("Theme", null), "Theme is stored as its enum number");
        SmokeAssert.Equal<string?>("[\"ada\",\"grace\"]", store.Get<string?>("Users", null), "Users is stored as a JSON array");

        var loaded = new SmokeRoundTripSettingsService(new SmokeMessengerService(), NullLogger.Instance, store).LocalSettings;

        SmokeAssert.Equal("nl-NL", loaded.Language, "Language");
        SmokeAssert.Equal(true, loaded.IsFullscreen, "IsFullscreen");
        SmokeAssert.Equal(Themes.Light, loaded.Theme, "Theme");
        SmokeAssert.Equal(true, loaded.IsAdvanced, "IsAdvanced");
        SmokeAssert.Equal(7, loaded.MigrationVersion, "MigrationVersion");
        SmokeAssert.Equal<string?>("token", loaded.RefreshToken, "RefreshToken");
        SmokeAssert.Equal(1234567890123L, loaded.Counter, "Counter");
        SmokeAssert.Equal(2.5d, loaded.Ratio, "Ratio");
        SmokeAssert.Equal(1.25f, loaded.Scale, "Scale");
        SmokeAssert.Equal(moment, loaded.Created, "Created");
        SmokeAssert.Equal(offsetMoment, loaded.Stamp, "Stamp");
        SmokeAssert.Equal<int?>(42, loaded.Limit, "Limit");
        SmokeAssert.Equal<bool?>(false, loaded.Flag, "Flag");
        SmokeAssert.Equal<long?>(99L, loaded.LongLimit, "LongLimit");
        SmokeAssert.Equal<double?>(0.5d, loaded.Weight, "Weight");
        SmokeAssert.Equal<float?>(3.5f, loaded.Zoom, "Zoom");
        SmokeAssert.Equal<DateTime?>(moment, loaded.LastSeen, "LastSeen");
        SmokeAssert.Equal<DateTimeOffset?>(offsetMoment, loaded.LastSeenOffset, "LastSeenOffset");
        SmokeAssert.Equal<Themes?>(Themes.Dark, loaded.OptionalTheme, "OptionalTheme");
        SmokeAssert.Equal(2, loaded.Users.Count, "Users count");
        SmokeAssert.Equal("grace", loaded.Users[1], "Users[1]");
        SmokeAssert.NotNull(loaded.AppInfo, "AppInfo");
        SmokeAssert.Equal("Sample", loaded.AppInfo!.Name, "AppInfo.Name");
        SmokeAssert.Equal(3, loaded.AppInfo.Level, "AppInfo.Level");

        return Task.FromResult("16 primitive, nullable and JSON settings and the application type round-tripped");
    }
}
