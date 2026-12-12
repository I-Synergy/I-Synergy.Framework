using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using Microsoft.Maui.Storage;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Scenarios for JSON preferences saved and read through the trim-safe overloads that take a source-generated
/// <c>JsonTypeInfo</c>. The backing store is an in-memory <see cref="IPreferences"/> so the JSON path is what is measured.
/// </summary>
public static class PreferencesScenarios
{
    /// <summary>
    /// Returns the preference scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Preferences: JSON round-trip through a preferences store (source-generated metadata)", false, JsonRoundTripAsync);
        yield return new SmokeScenario("Preferences: a missing key reads as null", false, MissingKeyReadsNullAsync);
    }

    private static Task<string> JsonRoundTripAsync()
    {
        IPreferences store = new SmokePreferencesStore();
        var saved = new SmokePreferences { Language = "nl-NL", IsFullscreen = true, Decimals = 3 };

        store.SetObject("preferences", saved, SmokeJsonContext.Default.SmokePreferences);
        var loaded = SmokeAssert.NotNull(store.GetObject<SmokePreferences>("preferences", SmokeJsonContext.Default.SmokePreferences), "loaded preferences");

        SmokeAssert.Equal("nl-NL", loaded.Language, "Language");
        SmokeAssert.Equal(true, loaded.IsFullscreen, "IsFullscreen");
        SmokeAssert.Equal(3, loaded.Decimals, "Decimals");
        return Task.FromResult($"Language={loaded.Language}, IsFullscreen={loaded.IsFullscreen}, Decimals={loaded.Decimals}");
    }

    private static Task<string> MissingKeyReadsNullAsync()
    {
        IPreferences store = new SmokePreferencesStore();
        var loaded = store.GetObject<SmokePreferences>("absent", SmokeJsonContext.Default.SmokePreferences);
        SmokeAssert.True(loaded is null, "a missing preference must read as null");
        return Task.FromResult("null");
    }
}
