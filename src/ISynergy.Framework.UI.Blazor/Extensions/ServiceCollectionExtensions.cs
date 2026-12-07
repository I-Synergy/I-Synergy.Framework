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
    /// Returns an instance of the <see cref="IServiceCollection"/> and configures all services without scanning
    /// assemblies. Views and view models must be registered explicitly in <paramref name="action"/>.
    /// Trim- and AOT-safe.
    /// </summary>
    /// <typeparam name="TContext">The application context type.</typeparam>
    /// <typeparam name="TCommonServices">The common services type.</typeparam>
    /// <typeparam name="TExceptionHandlerService">The exception handler service type.</typeparam>
    /// <typeparam name="TSettingsService">The settings service type.</typeparam>
    /// <typeparam name="TResource">The resource type for localization.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="infoService">The application info service.</param>
    /// <param name="action">Additional service configuration action.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
#pragma warning disable S2436 // Public DI extension method: the generic arity is fixed by the public API surface it configures.
    public static IServiceCollection ConfigureServices<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TContext,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommonServices,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TExceptionHandlerService,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSettingsService,
        TResource>(
        this IServiceCollection services,
        IConfiguration configuration,
        IInfoService infoService,
        Action<IServiceCollection> action)
        where TContext : class, IContext
        where TCommonServices : class, ICommonServices
        where TExceptionHandlerService : class, IExceptionHandlerService
        where TSettingsService : class, ISettingsService
        where TResource : class
#pragma warning restore S2436
    {
        AddFrameworkServices<TContext, TCommonServices, TSettingsService>(services, configuration, infoService, LoadLanguageResources<TResource>());
        services.TryAddSingleton<IExceptionHandlerService, TExceptionHandlerService>();
        services.RegisterFrameworkViewModels();

        action.Invoke(services);

        return services;
    }

    /// <summary>
    /// Returns an instance of the <see cref="IServiceCollection"/> and configures all services, scanning
    /// <paramref name="assembly"/> for ViewModels and Views.
    /// </summary>
    /// <typeparam name="TContext">The application context type.</typeparam>
    /// <typeparam name="TCommonServices">The common services type.</typeparam>
    /// <typeparam name="TExceptionHandlerService">The exception handler service type.</typeparam>
    /// <typeparam name="TSettingsService">The settings service type.</typeparam>
    /// <typeparam name="TResource">The resource type for localization.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="infoService">The application info service.</param>
    /// <param name="action">Additional service configuration action.</param>
    /// <param name="assembly">The assembly to scan for ViewModels and Views.</param>
    /// <param name="assemblyFilter">A filter function for assembly names.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    /// <remarks>
    /// Not trim-compatible because of the assembly scan. Use the overload without <c>assembly</c> and
    /// <c>assemblyFilter</c> and register views and view models explicitly when trimming.
    /// </remarks>
    [RequiresUnreferencedCode("Scans loaded assemblies for IView/IWindow/IViewModel implementors; not trim-compatible. Use the overload without assembly scanning when trimming.")]
#pragma warning disable S2436 // Public DI extension method: the generic arity is fixed by the public API surface it configures.
    public static IServiceCollection ConfigureServices<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TContext,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommonServices,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TExceptionHandlerService,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSettingsService,
        TResource>(
        this IServiceCollection services,
        IConfiguration configuration,
        IInfoService infoService,
        Action<IServiceCollection> action,
        Assembly assembly,
        Func<AssemblyName, bool> assemblyFilter)
        where TContext : class, IContext
        where TCommonServices : class, ICommonServices
        where TExceptionHandlerService : class, IExceptionHandlerService
        where TSettingsService : class, ISettingsService
        where TResource : class
#pragma warning restore S2436
    {
        AddFrameworkServices<TContext, TCommonServices, TSettingsService>(services, configuration, infoService, LoadLanguageResources<TResource>());
        services.TryAddSingleton<IExceptionHandlerService, TExceptionHandlerService>();

        services.RegisterAssemblies(assembly, assemblyFilter);

        action.Invoke(services);

        return services;
    }

    private static void AddFrameworkServices<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TContext,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommonServices,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSettingsService>(
        IServiceCollection services,
        IConfiguration configuration,
        IInfoService infoService,
        ILanguageService languageService)
        where TContext : class, IContext
        where TCommonServices : class, ICommonServices
        where TSettingsService : class, ISettingsService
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
        services.TryAddSingleton<IMessengerService, MessengerService>();
        services.TryAddSingleton<IBusyService, BusyService>();

        services.TryAddScoped<TContext>();
        services.TryAddScoped<IContext>(s => s.GetRequiredService<TContext>());

        services.TryAddScoped<ISettingsService, TSettingsService>();
        services.TryAddScoped<ILocalSettings>((s) => s.GetRequiredService<ISettingsService>().LocalSettings);
        services.TryAddScoped<IRoamingSettings>((s) => s.GetRequiredService<ISettingsService>().RoamingSettings);
        services.TryAddScoped<IGlobalSettings>((s) => s.GetRequiredService<ISettingsService>().GlobalSettings);
        services.TryAddScoped<IAuthenticationProvider, AuthenticationProvider>();

        services.TryAddSingleton<TCommonServices>();
        services.TryAddSingleton<ICommonServices>(s => s.GetRequiredService<TCommonServices>());

        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();

        services.AddHttpClient<IStaticAssetService, StaticAssetService>();

        services.TryAddTransient<IAntiforgeryHttpClientFactory, AntiforgeryHttpClientFactory>();

        services.TryAddSingleton<IFormFactorService, FormFactorService>();
        services.TryAddSingleton<RequestCancellationService>();
        services.TryAddScoped<IThemeService, ThemeService>();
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
