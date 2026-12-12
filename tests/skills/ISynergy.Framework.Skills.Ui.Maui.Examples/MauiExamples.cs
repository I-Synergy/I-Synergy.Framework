using ISynergy.Framework.Skills.Ui.StandIns;
using ISynergy.Framework.UI.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui.Hosting;

namespace ISynergy.Framework.Skills.Ui.Maui.Examples;

/// <summary>
/// Compiled source of the MAUI bootstrapper block in skills/isynergy-framework-ui/SKILL.md. The block is compiled, never run.
/// </summary>
internal static class MauiExamples
{
    public static void Configure(MauiAppBuilder builder)
    {
#region ui.maui-bootstrap
        builder
            .ConfigureServices<ExampleMauiApp, ExampleResources>()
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

public sealed partial class ExampleMauiApp : ISynergy.Framework.UI.Application
{
    protected override Task InitializeApplicationAsync() => Task.CompletedTask;
}
