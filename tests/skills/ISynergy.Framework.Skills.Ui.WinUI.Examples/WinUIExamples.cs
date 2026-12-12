using ISynergy.Framework.Skills.Ui.StandIns;
using ISynergy.Framework.UI.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace ISynergy.Framework.Skills.Ui.WinUI.Examples;

/// <summary>
/// Compiled source of the WinUI bootstrapper block in skills/isynergy-framework-ui/SKILL.md. The block is compiled, never run.
/// </summary>
internal static class WinUIExamples
{
    public static void Configure(IHostApplicationBuilder builder)
    {
#region ui.winui-bootstrap
        builder
            .ConfigureServices<ExampleWinUIApp, ExampleResources>()
            .UseContext<ExampleContext>()
            .UseCommonServices<ExampleCommonServices>()
            .UseExceptionHandler<ExampleExceptionHandlerService>()
            .UseSettings<ExampleSettingsService>()
            .RegisterTypes(appBuilder =>
            {
                appBuilder.Services.TryAddSingleton<ExampleService>();
            });
#endregion
    }
}

public sealed partial class ExampleWinUIApp : ISynergy.Framework.UI.Application
{
    protected override Task InitializeApplicationAsync() => Task.CompletedTask;
}
