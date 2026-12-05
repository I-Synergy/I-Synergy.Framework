using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using ISynergy.Framework.UI.Utilities;
using Microsoft.Maui.Graphics;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Scenarios for <c>ResourceUtility</c>: typed lookups that convert string resources to the requested type.
/// </summary>
public static class ResourceUtilityScenarios
{
    /// <summary>
    /// Returns the resource utility scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Resources: FindResource converts a string resource to a double", false, ConvertsDoubleAsync);
        yield return new SmokeScenario("Resources: FindResource converts a string resource to a color", false, ConvertsColorAsync);
        yield return new SmokeScenario("Resources: FindResource returns null for a missing key", false, MissingKeyAsync);
    }

    private static Task<string> ConvertsDoubleAsync()
    {
        var resources = new Microsoft.Maui.Controls.ResourceDictionary { ["Size"] = "12" };
        var value = resources.FindResource<double>("Size");
        SmokeAssert.Equal(12d, value, "Size as double");
        return Task.FromResult($"Size={value}");
    }

    private static Task<string> ConvertsColorAsync()
    {
        var resources = new Microsoft.Maui.Controls.ResourceDictionary { ["Accent"] = "#FF0078D4" };
        var color = SmokeAssert.NotNull(resources.FindResource<Color>("Accent"), "Accent");
        SmokeAssert.Equal(0.0f, color.Red, "Accent red");
        SmokeAssert.Equal(120f / 255f, color.Green, "Accent green");
        return Task.FromResult($"Accent=#{(int)(color.Red * 255):X2}{(int)(color.Green * 255):X2}{(int)(color.Blue * 255):X2}");
    }

    private static Task<string> MissingKeyAsync()
    {
        var resources = new Microsoft.Maui.Controls.ResourceDictionary();
        SmokeAssert.True(resources.FindResource<Color>("Absent") is null, "a missing key must return null");
        return Task.FromResult("null");
    }
}
