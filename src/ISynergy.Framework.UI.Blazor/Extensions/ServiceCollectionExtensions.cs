using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Options;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Globalization.Constants;
using ISynergy.Framework.Globalization.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Abstractions.Providers;
using ISynergy.Framework.UI.Abstractions.Security;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Options;
using ISynergy.Framework.UI.Providers;
using ISynergy.Framework.UI.Security;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

namespace ISynergy.Framework.UI.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the framework services shared by every application. Follow it with
    /// <see cref="UseContext{TContext}"/>, <see cref="UseCommonServices{TCommonServices}"/>,
    /// <see cref="UseExceptionHandler{TExceptionHandlerService}"/> and <see cref="UseSettings{TSettingsService}"/>,
    /// and finish with <see cref="RegisterTypes(IServiceCollection, Action{IServiceCollection})"/>.
    /// </summary>
    /// <typeparam name="TResource">The resource type for localization.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="infoService">The application info service.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection ConfigureServices<TResource>(
        this IServiceCollection services,
        IConfiguration configuration,
        IInfoService infoService)
        where TResource : class
    {
        AddFrameworkServices(services, configuration, infoService, LoadLanguageResources<TResource>());
        return services;
    }

    /// <summary>
    /// Registers the application context (scoped) as <typeparamref name="TContext"/> and <see cref="IContext"/>.
    /// </summary>
    /// <typeparam name="TContext">The application context type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection UseContext<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TContext>(this IServiceCollection services)
        where TContext : class, IContext
    {
        services.TryAddScoped<TContext>();
        services.TryAddScoped<IContext>(s => s.GetRequiredService<TContext>());
        return services;
    }

    /// <summary>
    /// Registers the common services (scoped) as <typeparamref name="TCommonServices"/> and <see cref="ICommonServices"/>.
    /// </summary>
    /// <typeparam name="TCommonServices">The common services type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection UseCommonServices<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommonServices>(this IServiceCollection services)
        where TCommonServices : class, ICommonServices
    {
        services.TryAddScoped<TCommonServices>();
        services.TryAddScoped<ICommonServices>(s => s.GetRequiredService<TCommonServices>());
        return services;
    }

    /// <summary>
    /// Registers the exception handler service (scoped).
    /// </summary>
    /// <typeparam name="TExceptionHandlerService">The exception handler service type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection UseExceptionHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TExceptionHandlerService>(this IServiceCollection services)
        where TExceptionHandlerService : class, IExceptionHandlerService
    {
        services.TryAddScoped<IExceptionHandlerService, TExceptionHandlerService>();
        return services;
    }

    /// <summary>
    /// Registers the settings service (scoped) together with its local, roaming and global settings.
    /// </summary>
    /// <typeparam name="TSettingsService">The settings service type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection UseSettings<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSettingsService>(this IServiceCollection services)
        where TSettingsService : class, ISettingsService
    {
        services.TryAddScoped<ISettingsService, TSettingsService>();
        services.TryAddScoped<ILocalSettings>((s) => s.GetRequiredService<ISettingsService>().LocalSettings);
        services.TryAddScoped<IRoamingSettings>((s) => s.GetRequiredService<ISettingsService>().RoamingSettings);
        services.TryAddScoped<IGlobalSettings>((s) => s.GetRequiredService<ISettingsService>().GlobalSettings);
        return services;
    }

    /// <summary>
    /// Registers the framework view models and invokes <paramref name="action"/> without scanning assemblies.
    /// Views and view models must be registered explicitly in <paramref name="action"/>. Trim- and AOT-safe.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="action">Additional service configuration action.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection RegisterTypes(
        this IServiceCollection services,
        Action<IServiceCollection> action)
    {
        services.RegisterFrameworkViewModels();

        action.Invoke(services);

        return services;
    }

    /// <summary>
    /// Scans <paramref name="assembly"/> for ViewModels and Views, then invokes <paramref name="action"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="action">Additional service configuration action.</param>
    /// <param name="assembly">The assembly to scan for ViewModels and Views.</param>
    /// <param name="assemblyFilter">A filter function for assembly names.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    /// <remarks>
    /// Not trim-compatible because of the assembly scan. Use the overload without <c>assembly</c> and
    /// <c>assemblyFilter</c> and register views and view models explicitly when trimming.
    /// </remarks>
    [RequiresUnreferencedCode("Scans loaded assemblies for IView/IWindow/IViewModel implementors; not trim-compatible. Use the overload without assembly scanning when trimming.")]
    public static IServiceCollection RegisterTypes(
        this IServiceCollection services,
        Action<IServiceCollection> action,
        Assembly assembly,
        Func<AssemblyName, bool> assemblyFilter)
    {
        services.RegisterAssemblies(assembly, assemblyFilter);

        action.Invoke(services);

        return services;
    }

    private static void AddFrameworkServices(
        IServiceCollection services,
        IConfiguration configuration,
        IInfoService infoService,
        ILanguageService languageService)
    {
        services.AddOptions();

        // Manual, trim-safe binding via the IConfigurationSection string indexer (case-insensitive,
        // same as ConfigurationBinder.Bind). NOTE: any property added to these option types later
        // must be bound explicitly here.
        var clientSection = configuration.GetSection(nameof(ClientApplicationOptions));
        services.Configure<ClientApplicationOptions>(options =>
        {
            options.ClientId = clientSection[nameof(ClientApplicationOptions.ClientId)];
            options.ClientSecret = clientSection[nameof(ClientApplicationOptions.ClientSecret)];
            options.Endpoint = clientSection[nameof(ClientApplicationOptions.Endpoint)];
        });

        var analyticSection = configuration.GetSection(nameof(AnalyticOptions));
        services.Configure<AnalyticOptions>(options =>
        {
            options.GoogleAnalyticsMeasurementId = analyticSection[nameof(AnalyticOptions.GoogleAnalyticsMeasurementId)];
            options.MicrosoftClarityProjectId = analyticSection[nameof(AnalyticOptions.MicrosoftClarityProjectId)];
        });

        services.TryAddSingleton<IInfoService>(s => infoService);
        services.TryAddSingleton<ILanguageService>(s => languageService);
        services.TryAddSingleton<ISupportedCulturesService>(s =>
            new SupportedCulturesService([CultureInfo.GetCultureInfo(GlobalizationConstants.DefaultCultureInfoName)]));
        // Scoped: on Blazor Server a scope is one circuit, so messages and busy state stay with one user.
        services.TryAddScoped<IMessengerService, MessengerService>();
        services.TryAddScoped<IBusyService, BusyService>();

        services.TryAddScoped<IAuthenticationProvider, AuthenticationProvider>();

        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();

        services.AddHttpClient<IStaticAssetService, StaticAssetService>();

        services.TryAddTransient<IAntiforgeryHttpClientFactory, AntiforgeryHttpClientFactory>();

        services.TryAddSingleton<IFormFactorService, FormFactorService>();
        services.TryAddScoped<RequestCancellationService>();
        services.TryAddScoped<IThemeService, ThemeService>();

        // The Blazor Application base class takes its four framework services as one ApplicationServices parameter.
        services.TryAddScoped(s => new ApplicationServices(
            s.GetRequiredService<ISettingsService>(),
            s.GetRequiredService<IDialogService>(),
            s.GetRequiredService<INavigationService>(),
            s.GetRequiredService<IApplicationLifecycleService>()));
    }

    /// <summary>
    /// Adds the application's resource manager to the shared language service.
    /// </summary>
    private static ILanguageService LoadLanguageResources<TResource>()
        where TResource : class
    {
        var languageService = LanguageService.Default;
        languageService.AddResourceManager(typeof(TResource));
        return languageService;
    }

    /// <summary>
    /// Configures the supported cultures for the application.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="cultures">The cultures to support.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection ConfigureSupportedCultures(this IServiceCollection services, params CultureInfo[] cultures)
    {
        services.Replace(ServiceDescriptor.Singleton<ISupportedCulturesService>(s =>
            new SupportedCulturesService(cultures)));
        return services;
    }
}
