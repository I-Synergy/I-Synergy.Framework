using ISynergy.Framework.UI.Options;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.Skills.Ui.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-ui/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class UiExamples
{
    public static ApplicationFeatures CreateFeatures()
    {
#region ui.features
        return new ApplicationFeatures { CheckForUpdatesInMicrosoftStore = true };
#endregion
    }

    public static void SignalLoaded(ILogger<ApplicationLifecycleService> logger)
    {
#region ui.lifecycle
        using var lifecycle = new ApplicationLifecycleService(logger);

        lifecycle.ApplicationLoaded += (sender, e) => logger.LogInformation("Application loaded");
        lifecycle.SignalApplicationLoaded();
#endregion
    }
}
