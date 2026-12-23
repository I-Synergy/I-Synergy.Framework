using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Models.Results;
using ISynergy.Framework.Core.Options;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Globalization.Constants;
using ISynergy.Framework.Globalization.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Abstractions.Providers;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Options;
using ISynergy.Framework.UI.Providers;
using ISynergy.Framework.UI.Services;
using ISynergy.Framework.UI.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Windows;

namespace ISynergy.Framework.UI.Extensions;

public static class WpfAppBuilderExtensions
{
    /// <summary>
    /// Registers the framework services shared by every application. Follow it with
    /// <see cref="UseContext{TContext}"/>, <see cref="UseCommonServices{TCommonServices}"/>,
    /// <see cref="UseExceptionHandler{TExceptionHandlerService}"/> and <see cref="UseSettings{TSettingsService}"/>,
    /// and finish with <see cref="RegisterTypes"/>.
    /// </summary>
    /// <typeparam name="TResource">The resource type for localization.</typeparam>
    /// <param name="wpfAppBuilder">The host builder.</param>
    /// <param name="infoService">The application info service.</param>
    /// <returns>The configured <see cref="IHostBuilder"/>.</returns>
    public static IHostBuilder ConfigureServices<TResource>(
        this IHostBuilder wpfAppBuilder,
        IInfoService infoService)
        where TResource : class
    {
        wpfAppBuilder.ConfigureServices((context, services) =>
        {
            services.AddOptions();

            // Manual, trim-safe binding via the IConfigurationSection string indexer (case-insensitive,
            // same as ConfigurationBinder.Bind). NOTE: any property added to this option type later
            // must be bound explicitly here.
            var clientSection = context.Configuration.GetSection(nameof(ClientApplicationOptions));
            services.Configure<ClientApplicationOptions>(options =>
            {
                options.ClientId = clientSection[nameof(ClientApplicationOptions.ClientId)];
                options.ClientSecret = clientSection[nameof(ClientApplicationOptions.ClientSecret)];
                options.Endpoint = clientSection[nameof(ClientApplicationOptions.Endpoint)];
            });

            var languageService = LanguageService.Default;
            languageService.AddResourceManager(typeof(TResource));

            services.TryAddSingleton<IInfoService>(s => infoService);
            services.TryAddSingleton<ILanguageService>(s => languageService);

            // Fallback: English-only if ConfigureSupportedCultures was not called
            services.TryAddSingleton<ISupportedCulturesService>(s =>
                new SupportedCulturesService([CultureInfo.GetCultureInfo(GlobalizationConstants.DefaultCultureInfoName)]));

            services.TryAddSingleton<IMessengerService, MessengerService>();

            services.TryAddSingleton<IAuthenticationProvider, AuthenticationProvider>();

            services.TryAddSingleton<IBusyService, BusyService>();
            services.TryAddSingleton<IClipboardService, ClipboardService>();
            services.TryAddSingleton<INavigationService, NavigationService>();
            services.TryAddSingleton<IBladeService, BladeService>();
            services.TryAddSingleton<BladeHostViewModel>();
            services.TryAddSingleton<IDialogService, DialogService>();
            services.TryAddSingleton<IFileService<FileResult>, FileService>();
            services.TryAddSingleton<IDispatcherService, DispatcherService>();
            services.TryAddSingleton<IApplicationLifecycleService, ApplicationLifecycleService>();
            services.TryAddSingleton<ITokenStorageService, TokenStorageService>();
            services.TryAddSingleton<IMigrationService, MigrationService>();
            services.TryAddSingleton<IThemeService, ThemeService>();
        });

        return wpfAppBuilder;
    }

    /// <summary>
    /// Registers the application context as <typeparamref name="TContext"/> and <see cref="IContext"/>.
    /// </summary>
    /// <typeparam name="TContext">The application context type.</typeparam>
    /// <param name="wpfAppBuilder">The host builder.</param>
    /// <returns>The configured <see cref="IHostBuilder"/>.</returns>
    public static IHostBuilder UseContext<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TContext>(this IHostBuilder wpfAppBuilder)
        where TContext : class, IContext
    {
        wpfAppBuilder.ConfigureServices((_, services) =>
        {
            services.TryAddSingleton<TContext>();
            services.TryAddSingleton<IContext>(s => s.GetRequiredService<TContext>());
        });

        return wpfAppBuilder;
    }

    /// <summary>
    /// Registers the common services as <typeparamref name="TCommonServices"/> and <see cref="ICommonServices"/>.
    /// </summary>
    /// <typeparam name="TCommonServices">The common services type.</typeparam>
    /// <param name="wpfAppBuilder">The host builder.</param>
    /// <returns>The configured <see cref="IHostBuilder"/>.</returns>
    public static IHostBuilder UseCommonServices<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommonServices>(this IHostBuilder wpfAppBuilder)
        where TCommonServices : class, ICommonServices
    {
        wpfAppBuilder.ConfigureServices((_, services) =>
        {
            services.TryAddSingleton<TCommonServices>();
            services.TryAddSingleton<ICommonServices>(s => s.GetRequiredService<TCommonServices>());
        });

        return wpfAppBuilder;
    }

    /// <summary>
    /// Registers the exception handler service.
    /// </summary>
    /// <typeparam name="TExceptionHandlerService">The exception handler service type.</typeparam>
    /// <param name="wpfAppBuilder">The host builder.</param>
    /// <returns>The configured <see cref="IHostBuilder"/>.</returns>
    public static IHostBuilder UseExceptionHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TExceptionHandlerService>(this IHostBuilder wpfAppBuilder)
        where TExceptionHandlerService : class, IExceptionHandlerService
    {
        wpfAppBuilder.ConfigureServices((_, services) =>
            services.TryAddSingleton<IExceptionHandlerService, TExceptionHandlerService>());

        return wpfAppBuilder;
    }

    /// <summary>
    /// Registers the settings service together with its local, roaming and global settings.
    /// </summary>
    /// <typeparam name="TSettingsService">The settings service type.</typeparam>
    /// <param name="wpfAppBuilder">The host builder.</param>
    /// <returns>The configured <see cref="IHostBuilder"/>.</returns>
    public static IHostBuilder UseSettings<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSettingsService>(this IHostBuilder wpfAppBuilder)
        where TSettingsService : class, ISettingsService
    {
        wpfAppBuilder.ConfigureServices((_, services) =>
        {
            services.TryAddSingleton<ISettingsService, TSettingsService>();
            services.TryAddSingleton<ILocalSettings>((s) => s.GetRequiredService<ISettingsService>().LocalSettings);
            services.TryAddSingleton<IRoamingSettings>((s) => s.GetRequiredService<ISettingsService>().RoamingSettings);
            services.TryAddSingleton<IGlobalSettings>((s) => s.GetRequiredService<ISettingsService>().GlobalSettings);
        });

        return wpfAppBuilder;
    }

    /// <summary>
    /// Scans <paramref name="assembly"/> for views, windows and view models, then invokes <paramref name="action"/>.
    /// </summary>
    /// <param name="wpfAppBuilder">The host builder.</param>
    /// <param name="action">Additional service configuration action.</param>
    /// <param name="assembly">The assembly to scan.</param>
    /// <param name="assemblyFilter">A filter function for assembly names.</param>
    /// <returns>The configured <see cref="IHostBuilder"/>.</returns>
    [RequiresUnreferencedCode("Scans loaded assemblies for IView/IWindow/IViewModel implementors through RegisterAssemblies; not trim-compatible. Types are only found if the application still references them.")]
    public static IHostBuilder RegisterTypes(
        this IHostBuilder wpfAppBuilder,
        Action<IConfiguration, IHostEnvironment, IServiceCollection> action,
        Assembly assembly,
        Func<AssemblyName, bool> assemblyFilter)
    {
        wpfAppBuilder.ConfigureServices((context, services) =>
        {
            services.RegisterAssemblies(assembly, assemblyFilter);

            action.Invoke(context.Configuration, context.HostingEnvironment, services);
        });

        return wpfAppBuilder;
    }

    /// <summary>
    /// Adds update integration.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="configuration"></param>
    /// <returns></returns>
    public static IServiceCollection AddUpdatesIntegration(this IServiceCollection services, IConfiguration configuration)
    {
        // Manual, trim-safe binding via the IConfigurationSection string indexer (case-insensitive,
        // same as ConfigurationBinder.Bind). NOTE: any property added to UpdateOptions later
        // must be bound explicitly here.
        var updateSection = configuration.GetSection(nameof(UpdateOptions));
        services.Configure<UpdateOptions>(options =>
        {
            options.Filename = updateSection[nameof(UpdateOptions.Filename)];
            options.VersionEndpoint = updateSection[nameof(UpdateOptions.VersionEndpoint)];
            options.DownloadEndpoint = updateSection[nameof(UpdateOptions.DownloadEndpoint)];
            options.ExpectedSha256 = updateSection[nameof(UpdateOptions.ExpectedSha256)];
            options.ExpectedPublisher = updateSection[nameof(UpdateOptions.ExpectedPublisher)];
            if (bool.TryParse(updateSection[nameof(UpdateOptions.AllowUnverifiedUpdates)], out var allowUnverified))
                options.AllowUnverifiedUpdates = allowUnverified;
            if (int.TryParse(updateSection[nameof(UpdateOptions.ApplicationId)], out var applicationId))
                options.ApplicationId = applicationId;
        });
        services.TryAddSingleton<IUpdateService, UpdateService>();
        return services;
    }

    public static IHostBuilder UseThemeColors(
        this IHostBuilder hostBuilder,
        Action<IList<string>>? configure = null)
    {
        hostBuilder.ConfigureServices((_, services) =>
            services.Configure<ThemeColorOptions>(options =>
                configure?.Invoke(options.AvailableColors)));
        return hostBuilder;
    }

    public static ResourceDictionary AddToResourceDictionary<T>(this ResourceDictionary resources, IServiceProvider serviceProvider, string? key = null, Func<T>? implementation = null)
    {
        if (string.IsNullOrEmpty(key))
            key = typeof(T).Name;

        if (resources[key] is not null)
            resources.Remove(key);

        if (implementation is not null)
            resources.Add(key, implementation.Invoke());
        else
            resources.Add(key, serviceProvider.GetService(typeof(T)));

        return resources;
    }

    /// <summary>
    /// Configures the list of cultures the application supports.
    /// English ("en") is always included automatically and serves as the default.
    /// </summary>
    /// <param name="hostBuilder">The host builder.</param>
    /// <param name="configure">A delegate that adds cultures using the builder.</param>
    /// <returns>The configured <see cref="IHostBuilder"/>.</returns>
    public static IHostBuilder ConfigureSupportedCultures(
        this IHostBuilder hostBuilder,
        Action<ISupportedCulturesBuilder> configure)
    {
        hostBuilder.ConfigureServices((_, services) =>
        {
            var builder = new SupportedCulturesBuilder();
            configure(builder);
            services.Replace(ServiceDescriptor.Singleton<ISupportedCulturesService>(
                s => new SupportedCulturesService(builder.Build())));
        });
        return hostBuilder;
    }
}
