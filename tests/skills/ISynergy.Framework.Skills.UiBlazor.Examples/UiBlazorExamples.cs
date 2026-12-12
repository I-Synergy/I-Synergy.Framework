using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.Skills.Ui.StandIns;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI;
using ISynergy.Framework.UI.Abstractions.Security;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Options;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using System.Globalization;
using System.Windows.Input;

namespace ISynergy.Framework.Skills.UiBlazor.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-ui-blazor/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
public static class UiBlazorExamples
{
    public static void Configure(IServiceCollection services, IConfiguration configuration, IInfoService infoService)
    {
#region ui-blazor.bootstrap
        services
            .ConfigureServices<ExampleResources>(configuration, infoService)
            .UseContext<ExampleContext>()               // scoped, as TContext and IContext
            .UseCommonServices<ExampleCommonServices>() // singleton, as TCommonServices and ICommonServices
            .UseExceptionHandler<ExampleExceptionHandlerService>()
            .UseSettings<ExampleSettingsService>()      // scoped, as ISettingsService and ILocalSettings, IRoamingSettings, IGlobalSettings
            .RegisterTypes(s =>
            {
                s.TryAddScoped<ExampleService>();
            });
#endregion
    }

#region ui-blazor.application
    public sealed class ExampleApplication(
        ICommonServices commonServices,
        ApplicationServices applicationServices,
        IExceptionHandlerService exceptionHandlerService,
        IMessengerService messengerService,
        IOptions<ApplicationFeatures> features,
        IConfiguration configuration,
        ILogger<ExampleApplication> logger)
        : Application(commonServices, applicationServices, exceptionHandlerService, messengerService, features, configuration, logger)
    {
        protected override Task InitializeApplicationAsync() => Task.CompletedTask;
    }
#endregion

#region ui-blazor.command-binding
    public abstract class CommandComponent : ComponentBase
    {
        protected EventCallback<MouseEventArgs> SaveClick(ICommand command) => this.CommandClick(command);

        protected Dictionary<string, object> SaveButton(ICommand command) => this.CommandBinding(command);
    }
#endregion

    public static IServiceCollection UseCultures(IServiceCollection services)
    {
#region ui-blazor.cultures
        return services.ConfigureSupportedCultures(CultureInfo.GetCultureInfo("nl"), CultureInfo.GetCultureInfo("de"));
#endregion
    }

    public static Task FocusName(IJSRuntime jsRuntime)
    {
#region ui-blazor.focus
        return jsRuntime.FocusElementById("name");
#endregion
    }

    public static void UseDarkTheme(IThemeService themeService)
    {
#region ui-blazor.theme
        themeService.SetTheme(Themes.Dark);
#endregion
    }

    public static Task<HttpClient> CreateClient(IAntiforgeryHttpClientFactory factory)
    {
#region ui-blazor.antiforgery
        return factory.CreateClientAsync("authorizedClient");
#endregion
    }

    public static Task<string?> LoadTerms(IStaticAssetService assets)
    {
#region ui-blazor.static-asset
        return assets.GetAsync("/content/terms.html", useCache: false);
#endregion
    }
}
