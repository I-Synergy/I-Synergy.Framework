using ISynergy.Framework.Globalization.Services;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using ISynergy.Framework.UI.Markup;
using Microsoft.Maui.Controls;
using System.Globalization;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Scenarios for localization lookups: the language service, the <c>GetString</c> markup and the
/// <c>LocalizedStrings</c> markup, which must follow a culture change.
/// </summary>
public static class LocalizationScenarios
{
    /// <summary>
    /// Returns the localization scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Localization: LanguageService resolves a library key", false, ServiceResolvesKeyAsync);
        yield return new SmokeScenario("Localization: GetString markup resolves the same key", false, GetStringMarkupAsync);
        yield return new SmokeScenario("Localization: LocalizedStrings markup follows a culture change", true, LocalizedStringsFollowsCultureAsync);
    }

    private static Task<string> ServiceResolvesKeyAsync()
    {
        var services = new SmokeCommonServices();
        var text = services.LanguageService.GetString("Search");
        SmokeAssert.True(!string.IsNullOrWhiteSpace(text), "LanguageService.GetString(\"Search\") returned no text");
        return Task.FromResult(text);
    }

    private static Task<string> GetStringMarkupAsync()
    {
        // SmokeCommonServices creates the LanguageService that becomes LanguageService.Default.
        _ = new SmokeCommonServices();
        var text = SmokeAssert.NotNull(new GetStringExtension { Key = "Search" }.ProvideValue(null!), "GetString value");
        SmokeAssert.Equal(LanguageService.Default.GetString("Search"), text, "GetString text");
        return Task.FromResult(text);
    }

    private static Task<string> LocalizedStringsFollowsCultureAsync()
    {
        _ = new SmokeCommonServices();
        var original = CultureInfo.CurrentUICulture;

        try
        {
            var label = new Label();
            var binding = new LocalizedStringsExtension { Key = "Search" }.ProvideValue(null!);
            label.SetBinding(Label.TextProperty, binding);

            CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            ISynergy.Framework.Globalization.Services.LocalizedStrings.Default.Refresh();
            var english = label.Text;
            SmokeAssert.Equal(LanguageService.Default.GetString("Search"), english, "English label text");

            CultureInfo.CurrentUICulture = new CultureInfo("nl-NL");
            ISynergy.Framework.Globalization.Services.LocalizedStrings.Default.Refresh();
            var dutch = label.Text;
            SmokeAssert.Equal(LanguageService.Default.GetString("Search"), dutch, "Dutch label text after culture change");

            label.RemoveBinding(Label.TextProperty);
            return Task.FromResult($"en='{english}', nl='{dutch}'");
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
            ISynergy.Framework.Globalization.Services.LocalizedStrings.Default.Refresh();
        }
    }
}
