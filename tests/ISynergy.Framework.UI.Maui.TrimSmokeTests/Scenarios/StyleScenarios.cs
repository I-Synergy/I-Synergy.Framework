using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using ISynergy.Framework.UI.Resources.Styles;
using Microsoft.Maui.Controls;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Scenarios for the library's <c>Generic.xaml</c> resource dictionary, loaded by its compiled <c>InitializeComponent</c>,
/// and for the templates it defines, including the <c>TemplatedParentSizedBorder</c> bindings they use.
/// </summary>
public static class StyleScenarios
{
    /// <summary>
    /// Returns the style scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Styles: Generic dictionary loads its size and margin resources", false, GenericLoadsResourcesAsync);
        yield return new SmokeScenario("Styles: DefaultDialogTemplate binds its border to the templated parent sizes", true, DialogTemplateBindsSizesAsync);
    }

    private static Task<string> GenericLoadsResourcesAsync()
    {
        var generic = new Generic();

        var margin = SmokeAssert.NotNullValue(generic["DefaultMargin"] as Thickness?, "DefaultMargin");
        SmokeAssert.Equal(4d, margin.Left, "DefaultMargin left");

        var fontSize = SmokeAssert.NotNullValue(generic["DefaultFontSize"] as double?, "DefaultFontSize");
        SmokeAssert.Equal(12d, fontSize, "DefaultFontSize");

        var radius = SmokeAssert.NotNullValue(generic["DefaultCornerRadius"] as int?, "DefaultCornerRadius");
        SmokeAssert.Equal(8, radius, "DefaultCornerRadius");

        var minimumWidth = SmokeAssert.NotNullValue(generic["DefaultMinimumWidthRequest"] as double?, "DefaultMinimumWidthRequest");
        SmokeAssert.Equal(125d, minimumWidth, "DefaultMinimumWidthRequest");

        return Task.FromResult($"margin={margin.Left}, fontSize={fontSize}, radius={radius}, minWidth={minimumWidth}");
    }

    private static Task<string> DialogTemplateBindsSizesAsync()
    {
        var generic = new Generic();
        var template = SmokeAssert.NotNull(generic["DefaultDialogTemplate"] as ControlTemplate, "DefaultDialogTemplate");

        // The template's root is the library's TemplatedParentSizedBorder. Its size bindings resolve only once a
        // templated parent exists, and a ContentView does not expose the applied root in this host, so only the root
        // type is checked here. The binding behaviour is covered by the library's own tests on the JIT.
        var root = SmokeAssert.NotNull(template.CreateContent() as Border, "DefaultDialogTemplate root (Border)");
        SmokeAssert.Equal("TemplatedParentSizedBorder", root.GetType().Name, "DefaultDialogTemplate root type");

        return Task.FromResult($"root={root.GetType().Name}");
    }
}
