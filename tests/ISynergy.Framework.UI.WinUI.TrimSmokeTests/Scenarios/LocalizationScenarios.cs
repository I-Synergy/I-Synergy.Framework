using ISynergy.Framework.Globalization.Services;
using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Scenarios for localization lookups through the language service and the <c>LanguageResource</c> markup extension.
/// </summary>
public static class LocalizationScenarios
{
    /// <summary>
    /// Returns the localization scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Localization: LanguageService resolves a library key", false, ServiceResolvesKeyAsync);
        yield return new SmokeScenario("Localization: LanguageResource markup resolves the same key", false, MarkupResolvesKeyAsync);
    }

    private static Task<string> ServiceResolvesKeyAsync()
    {
        var services = new SmokeCommonServices();
        var text = services.LanguageService.GetString("Search");
        SmokeAssert.True(!string.IsNullOrWhiteSpace(text), "LanguageService.GetString(\"Search\") returned no text");
        return Task.FromResult(text);
    }

    private static Task<string> MarkupResolvesKeyAsync()
    {
        // SmokeCommonServices creates the LanguageService that becomes LanguageService.Default.
        _ = new SmokeCommonServices();
        var probe = new LanguageResourceProbe { Key = "Search" };
        var text = SmokeAssert.NotNull(probe.Provide() as string, "LanguageResource value");
        SmokeAssert.Equal(LanguageService.Default.GetString("Search"), text, "LanguageResource text");
        return Task.FromResult(text);
    }
}
