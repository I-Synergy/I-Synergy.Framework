using System.Reflection;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Describes how this smoke app was built.
/// </summary>
internal static class SmokeBuild
{
    /// <summary>
    /// "trimmed" for a trimmed publish, otherwise "untrimmed"; recorded by the project file at build time.
    /// </summary>
    public static string Kind { get; } = typeof(SmokeBuild).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == "SmokeBuildKind")?.Value ?? "unknown";
}
