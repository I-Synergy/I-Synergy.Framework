using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Skills.Ui.StandIns;
using ISynergy.Framework.UI.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace ISynergy.Framework.Skills.Ui.Wpf.Examples;

/// <summary>
/// Compiled source of the WPF bootstrapper block in skills/isynergy-framework-ui/SKILL.md. The block is compiled, never run.
/// </summary>
internal static class WpfExamples
{
    [RequiresUnreferencedCode("RegisterTypes with an assembly scan is not trim-compatible.")]
    public static IHostBuilder Configure(IHostBuilder hostBuilder, IInfoService infoService, Assembly mainAssembly)
    {
#region ui.wpf-bootstrap
        hostBuilder
            .ConfigureServices<ExampleResources>(infoService)
            .UseContext<ExampleContext>()
            .UseCommonServices<ExampleCommonServices>()
            .UseExceptionHandler<ExampleExceptionHandlerService>()
            .UseSettings<ExampleSettingsService>()
            .RegisterTypes(
                (IConfiguration configuration, IHostEnvironment environment, IServiceCollection services) =>
                {
                    services.TryAddSingleton<ExampleService>();
                },
                mainAssembly,
                assemblyName => assemblyName.Name?.StartsWith("ISynergy.Framework", StringComparison.Ordinal) == true);
#endregion

        return hostBuilder;
    }
}

public sealed class ExampleWpfApp(IHost host) : ISynergy.Framework.UI.Application(host)
{
    protected override Task InitializeApplicationAsync() => Task.CompletedTask;
}
