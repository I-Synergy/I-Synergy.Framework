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
using ISynergy.Framework.UI.ViewModels;
using ISynergy.Framework.UI.Options;
using ISynergy.Framework.UI.Providers;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

using Windows.ApplicationModel.Activation;

namespace ISynergy.Framework.UI.Extensions;

public static class WindowsAppBuilderExtensions
{
    /// <summary>
    /// Registers the framework services shared by every application. Follow it with
    /// <see cref="UseContext{TContext}"/>, <see cref="UseCommonServices{TCommonServices}"/>,
    /// <see cref="UseExceptionHandler{TExceptionHandlerService}"/> and <see cref="UseSettings{TSettingsService}"/>,
    /// and finish with <see cref="RegisterTypes(IHostApplicationBuilder, Action{IHostApplicationBuilder})"/>.
    /// </summary>
    /// <typeparam name="TApplication">The application type.</typeparam>
    /// <typeparam name="TResource">The resource type for localization.</typeparam>
    /// <param name="appBuilder">The host application builder.</param>
    /// <returns>The configured <see cref="IHostApplicationBuilder"/>.</returns>
    public static IHostApplicationBuilder ConfigureServices<TApplication, TResource>(this IHostApplicationBuilder appBuilder)
        where TApplication : Application
        where TResource : class
    {
        AddFrameworkServices<TApplication, TResource>(appBuilder);
        return appBuilder;
    }

    /// <summary>
    /// Registers the application context as <typeparamref name="TContext"/> and <see cref="IContext"/>.
    /// </summary>
    /// <typeparam name="TContext">The application context type.</typeparam>
    /// <param name="appBuilder">The host application builder.</param>
    /// <returns>The configured <see cref="IHostApplicationBuilder"/>.</returns>
    public static IHostApplicationBuilder UseContext<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TContext>(this IHostApplicationBuilder appBuilder)
        where TContext : class, IContext
    {
        appBuilder.Services.TryAddSingleton<TContext>();
        appBuilder.Services.TryAddSingleton<IContext>(s => s.GetRequiredService<TContext>());
        return appBuilder;
    }

    /// <summary>
    /// Registers the common services as <typeparamref name="TCommonServices"/> and <see cref="ICommonServices"/>.
    /// </summary>
    /// <typeparam name="TCommonServices">The common services type.</typeparam>
    /// <param name="appBuilder">The host application builder.</param>
    /// <returns>The configured <see cref="IHostApplicationBuilder"/>.</returns>
    public static IHostApplicationBuilder UseCommonServices<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommonServices>(this IHostApplicationBuilder appBuilder)
        where TCommonServices : class, ICommonServices
    {
        appBuilder.Services.TryAddSingleton<TCommonServices>();
        appBuilder.Services.TryAddSingleton<ICommonServices>(s => s.GetRequiredService<TCommonServices>());
        return appBuilder;
    }

    /// <summary>
    /// Registers the exception handler service.
    /// </summary>
    /// <typeparam name="TExceptionHandlerService">The exception handler service type.</typeparam>
    /// <param name="appBuilder">The host application builder.</param>
    /// <returns>The configured <see cref="IHostApplicationBuilder"/>.</returns>
    public static IHostApplicationBuilder UseExceptionHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TExceptionHandlerService>(this IHostApplicationBuilder appBuilder)
        where TExceptionHandlerService : class, IExceptionHandlerService
    {
        appBuilder.Services.TryAddSingleton<IExceptionHandlerService, TExceptionHandlerService>();
        return appBuilder;
    }

    /// <summary>
    /// Registers the settings service together with its local, roaming and global settings.
    /// </summary>
    /// <typeparam name="TSettingsService">The settings service type.</typeparam>
    /// <param name="appBuilder">The host application builder.</param>
    /// <returns>The configured <see cref="IHostApplicationBuilder"/>.</returns>
    public static IHostApplicationBuilder UseSettings<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSettingsService>(this IHostApplicationBuilder appBuilder)
        where TSettingsService : class, ISettingsService
    {
        appBuilder.Services.TryAddSingleton<ISettingsService, TSettingsService>();
        appBuilder.Services.TryAddSingleton<ILocalSettings>((s) => s.GetRequiredService<ISettingsService>().LocalSettings);
        appBuilder.Services.TryAddSingleton<IRoamingSettings>((s) => s.GetRequiredService<ISettingsService>().RoamingSettings);
        appBuilder.Services.TryAddSingleton<IGlobalSettings>((s) => s.GetRequiredService<ISettingsService>().GlobalSettings);
        return appBuilder;
    }

    /// <summary>
    /// Registers the framework's own views, windows and view models, then invokes <paramref name="action"/>.
    /// </summary>
    /// <param name="appBuilder">The host application builder.</param>
    /// <param name="action">Additional service configuration action.</param>
    /// <returns>The configured <see cref="IHostApplicationBuilder"/>.</returns>
    /// <remarks>
    /// Trim- and AOT-safe: nothing is discovered by scanning. Register views, windows and view models explicitly in
    /// <paramref name="action"/> with <c>RegisterView</c>, <c>RegisterWindow</c> and <c>RegisterViewModel</c>.
    /// </remarks>
    public static IHostApplicationBuilder RegisterTypes(
        this IHostApplicationBuilder appBuilder,
        Action<IHostApplicationBuilder> action)
    {
        appBuilder.Services.RegisterHeadFrameworkTypes();

        action.Invoke(appBuilder);

        return appBuilder;
    }

    /// <summary>
    /// Scans <paramref name="assembly"/> for views, windows and view models, then invokes <paramref name="action"/>.
    /// </summary>
    /// <param name="appBuilder">The host application builder.</param>
    /// <param name="action">Additional service configuration action.</param>
    /// <param name="assembly">The assembly to scan.</param>
    /// <param name="assemblyFilter">A filter function for assembly names.</param>
    /// <returns>The configured <see cref="IHostApplicationBuilder"/>.</returns>
    [RequiresUnreferencedCode("Scans loaded assemblies for IView/IWindow/IViewModel implementors; not trim-compatible. Use the overload without assembly scanning when trimming.")]
    public static IHostApplicationBuilder RegisterTypes(
        this IHostApplicationBuilder appBuilder,
        Action<IHostApplicationBuilder> action,
        Assembly assembly,
        Func<AssemblyName, bool> assemblyFilter)
    {
        appBuilder.Services.RegisterAssemblies(assembly, assemblyFilter);

        action.Invoke(appBuilder);

        return appBuilder;
    }

    /// <summary>
    /// Registers the views, windows and view models that assembly scanning would find in the framework's own
    /// assemblies, so the built-in dialogs and selection views work without scanning.
    /// </summary>
    internal static void RegisterHeadFrameworkTypes(this IServiceCollection services)
    {
        services.RegisterFrameworkViewModels();
        services.RegisterViewModel(typeof(ViewModels.SplashScreenViewModel));
        services.RegisterView(typeof(SingleSelectionView));
        services.RegisterView(typeof(MultipleSelectionView));
        services.RegisterWindow(typeof(NoteWindow));
    }

    private static void AddFrameworkServices<TApplication, TResource>(IHostApplicationBuilder appBuilder)
        where TApplication : Application
        where TResource : class
    {
        appBuilder.Services.AddOptions();

        // Manual, trim-safe binding via the IConfigurationSection string indexer (case-insensitive,
        // same as ConfigurationBinder.Bind). NOTE: any property added to these option types later
        // must be bound explicitly here.
        var featuresSection = appBuilder.Configuration.GetSection(nameof(ApplicationFeatures));
        appBuilder.Services.Configure<ApplicationFeatures>(options =>
            options.CheckForUpdatesInMicrosoftStore =
                bool.TryParse(featuresSection[nameof(ApplicationFeatures.CheckForUpdatesInMicrosoftStore)], out var check) && check);

        var clientSection = appBuilder.Configuration.GetSection(nameof(ClientApplicationOptions));
        appBuilder.Services.Configure<ClientApplicationOptions>(options =>
        {
            options.ClientId = clientSection[nameof(ClientApplicationOptions.ClientId)];
            options.ClientSecret = clientSection[nameof(ClientApplicationOptions.ClientSecret)];
            options.Endpoint = clientSection[nameof(ClientApplicationOptions.Endpoint)];
        });

        var mainAssembly = Assembly.GetAssembly(typeof(TApplication));
        if (mainAssembly is not null)
        {
            var infoService = InfoService.Default;
            infoService.LoadAssembly(mainAssembly);
        }

        var languageService = LanguageService.Default;
        languageService.AddResourceManager(typeof(TResource));

        appBuilder.Services.TryAddSingleton<IInfoService>(s => InfoService.Default);
        appBuilder.Services.TryAddSingleton<ILanguageService>(s => languageService);

        // Fallback: English-only if ConfigureSupportedCultures was not called.
        // A concrete array (not a collection expression) keeps CsWinRT's trimming/AOT analyzer
        // quiet: a collection expression cannot infer a concrete type for IEnumerable<CultureInfo>.
        appBuilder.Services.TryAddSingleton<ISupportedCulturesService>(s =>
            new SupportedCulturesService(new[] { CultureInfo.GetCultureInfo(GlobalizationConstants.DefaultCultureInfoName) }));

        appBuilder.Services.TryAddSingleton<IMessengerService, MessengerService>();

        appBuilder.Services.TryAddSingleton<IAuthenticationProvider, AuthenticationProvider>();
        appBuilder.Services.TryAddSingleton<IMigrationService, MigrationService>();
        appBuilder.Services.TryAddSingleton<IThemeService, ThemeService>();

        appBuilder.Services.TryAddSingleton<ITokenStorageService, TokenStorageService>();
        appBuilder.Services.TryAddSingleton<IApplicationLifecycleService, ApplicationLifecycleService>();
        appBuilder.Services.TryAddSingleton<IDispatcherService, DispatcherService>();
        appBuilder.Services.TryAddSingleton<INavigationService, NavigationService>();
        appBuilder.Services.TryAddSingleton<IBladeService, BladeService>();
        appBuilder.Services.TryAddSingleton<BladeHostViewModel>();
        appBuilder.Services.TryAddSingleton<IBusyService, BusyService>();
        appBuilder.Services.TryAddSingleton<DialogService>();
        appBuilder.Services.TryAddSingleton<IDialogService>(sp => sp.GetRequiredService<DialogService>());
        appBuilder.Services.TryAddSingleton<IClipboardService, ClipboardService>();
        appBuilder.Services.TryAddSingleton<IFileService<FileResult>, FileService>();
    }

    /// <summary>
    /// Registers callbacks that are invoked when a second instance redirects its
    /// activation (protocol URI, command-line args, etc.) to this instance.
    /// <para>
    /// Separate from single-instance enforcement (handled by WindowsAppSdkHost).
    /// This method only handles WHAT to do with the activation arguments.
    /// </para>
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="defaultAction">Called with command-line arguments (fallback).</param>
    /// <param name="protocolAction">Called for protocol URI activations (myapp://...).</param>
    /// <param name="launchAction">Called for standard launch activations.</param>
    public static IHostApplicationBuilder ConfigureActivationHandlers(
        this IHostApplicationBuilder builder,
        Action<string[]> defaultAction,
        Action<ProtocolActivatedEventArgs> protocolAction,
        Action<LaunchActivatedEventArgs> launchAction)
    {
        AppActivationExtensions.SetCallbacks(defaultAction, protocolAction, launchAction);
        return builder;
    }

    /// <summary>
    /// Enables single-instance behavior. When a second instance is launched, its
    /// activation is redirected to the first instance and the second process exits.
    /// <para>
    /// Without this call, multiple instances can run simultaneously.
    /// </para>
    /// </summary>
    public static IHostApplicationBuilder ConfigureSingleInstance(this IHostApplicationBuilder builder)
    {
        AppActivationExtensions.IsSingleInstanceEnabled = true;
        return builder;
    }

    /// <summary>
    /// Configures the list of cultures the application supports.
    /// English ("en") is always included automatically and serves as the default.
    /// </summary>
    /// <param name="appBuilder">The host application builder.</param>
    /// <param name="configure">A delegate that adds cultures using the builder.</param>
    /// <returns>The configured <see cref="IHostApplicationBuilder"/>.</returns>
    public static IHostApplicationBuilder ConfigureSupportedCultures(
        this IHostApplicationBuilder appBuilder,
        Action<ISupportedCulturesBuilder> configure)
    {
        var builder = new SupportedCulturesBuilder();
        configure(builder);
        appBuilder.Services.Replace(ServiceDescriptor.Singleton<ISupportedCulturesService>(
            s => new SupportedCulturesService(builder.Build())));
        return appBuilder;
    }

    /// <summary>
    /// Registers the available theme colors that users can select in the application.
    /// </summary>
    /// <param name="appBuilder">The host application builder.</param>
    /// <param name="configure">A delegate to populate the list of available color hex strings.</param>
    /// <returns>The configured <see cref="IHostApplicationBuilder"/>.</returns>
    public static IHostApplicationBuilder UseThemeColors(
        this IHostApplicationBuilder appBuilder,
        Action<IList<string>>? configure = null)
    {
        appBuilder.Services.Configure<ThemeColorOptions>(options =>
            configure?.Invoke(options.AvailableColors));
        return appBuilder;
    }
}
