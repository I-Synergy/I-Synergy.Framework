using System.Diagnostics.CodeAnalysis;

#region automations.usings
using ISynergy.Framework.Automations;
using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Actions;
using ISynergy.Framework.Automations.Conditions;
using ISynergy.Framework.Automations.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
#endregion

namespace ISynergy.Framework.Skills.Automations.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-automations/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
public static class AutomationsExamples
{
    [RequiresUnreferencedCode("AddAutomationServices binds options by reflection.")]
    [RequiresDynamicCode("AddAutomationServices binds options by reflection.")]
    public static void Register(IServiceCollection services, IConfiguration configuration)
    {
#region automations.registration
        services.AddSingleton<IAutomationManager, InMemoryAutomationManager>();
        services.AddSingleton<IActionManager, InMemoryActionManager>();
        services.AddAutomationServices(configuration);
#endregion
    }

    public static Automation CreateOverheatAutomation()
    {
#region automations.define
        var automation = new Automation
        {
            Name = "Overheat alert",
            IsActive = true,
            ExecutionTimeout = TimeSpan.FromSeconds(10),
        };

        automation.Conditions.Add(new Condition<SensorReading>(automation.AutomationId, reading => reading.Temperature > 80));
        automation.Actions.Add(new CommandAction(automation.AutomationId, new AlertCommand(), "overheat"));
        return automation;
#endregion
    }

    public static async Task<bool> ExecuteAsync(IAutomationService automationService, Automation automation, SensorReading reading, CancellationToken cancellationToken)
    {
#region automations.execute
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        ActionResult result = await automationService.ExecuteAsync(automation, reading, timeout);
        return result.Succeeded;
#endregion
    }
}
