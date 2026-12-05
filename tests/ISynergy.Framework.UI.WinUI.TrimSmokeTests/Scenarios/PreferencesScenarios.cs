using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using Windows.Storage;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Scenarios for JSON preferences saved to and read from a storage folder with the trim-safe overloads.
/// </summary>
public static class PreferencesScenarios
{
    /// <summary>
    /// Returns the preference scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Preferences: JSON round-trip through a storage folder (source-generated metadata)", false, JsonRoundTripAsync);
        yield return new SmokeScenario("Preferences: a missing file reads as null", false, MissingFileReadsNullAsync);
    }

    private static async Task<string> JsonRoundTripAsync()
    {
        var directory = CreateDirectory();
        try
        {
            var folder = await StorageFolder.GetFolderFromPathAsync(directory);
            var saved = new SmokePreferences { Language = "nl-NL", IsFullscreen = true, Decimals = 3 };

            await folder.SaveAsync("preferences", saved, SmokeJsonContext.Default.SmokePreferences);
            var loaded = await folder.ReadAsync("preferences", SmokeJsonContext.Default.SmokePreferences);

            var preferences = SmokeAssert.NotNull(loaded, "loaded preferences");
            SmokeAssert.Equal("nl-NL", preferences.Language, "Language");
            SmokeAssert.Equal(true, preferences.IsFullscreen, "IsFullscreen");
            SmokeAssert.Equal(3, preferences.Decimals, "Decimals");
            return $"Language={preferences.Language}, IsFullscreen={preferences.IsFullscreen}, Decimals={preferences.Decimals}";
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task<string> MissingFileReadsNullAsync()
    {
        var directory = CreateDirectory();
        try
        {
            var folder = await StorageFolder.GetFolderFromPathAsync(directory);
            var loaded = await folder.ReadAsync("absent", SmokeJsonContext.Default.SmokePreferences);
            SmokeAssert.True(loaded is null, "a missing preferences file must read as null");
            return "null";
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ISynergy.TrimSmoke." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
