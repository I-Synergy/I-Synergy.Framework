using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Options;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Globalization.Constants;
using ISynergy.Framework.Globalization.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Abstractions.Providers;
using ISynergy.Framework.UI.Abstractions.Services;
using CommunityToolkit.Maui;
using ISynergy.Framework.UI.Options;
using ISynergy.Framework.UI.Providers;
using ISynergy.Framework.UI.Services;
using ISynergy.Framework.UI.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using FileResult = ISynergy.Framework.Core.Models.Results.FileResult;

namespace ISynergy.Framework.UI.Extensions;

public static class MauiAppBuilderExtensions
{
    /// <summary>
    /// Returns an instance of the <see cref="MauiAppBuilder"/> and adds logging with a custom configuration action.
    /// </summary>
    /// <param name="appBuilder"></param>
    /// <param name="logging"></param>
    /// <returns></returns>
    public static MauiAppBuilder ConfigureLogging(this MauiAppBuilder appBuilder, Action<ILoggingBuilder, IConfiguration> logging)
    {
        appBuilder.Services.AddLogging();

        // Register singleton action
        appBuilder.Services.TryAddSingleton<ILogger>((s) => LoggerFactory.Create(builder =>
        {
            builder.AddDebug();
            builder.SetMinimumLevel(LogLevel.Trace);
        }).CreateLogger(AppDomain.CurrentDomain.FriendlyName));

#if DEBUG
        appBuilder.Logging.AddDebug();
#endif

        logging.Invoke(appBuilder.Logging, appBuilder.Configuration);

        return appBuilder;
    }

    /// <summary>
    /// Registers the framework services shared by every application. Follow it with
    /// <see cref="UseContext{TContext}"/>, <see cref="UseCommonServices{TCommonServices}"/>,
    /// <see cref="UseExceptionHandler{TExceptionHandlerService}"/> and <see cref="UseSettings{TSettingsService}"/>,
    /// and finish with <see cref="RegisterTypes(MauiAppBuilder, Action{MauiAppBuilder})"/>.
    /// </summary>
    /// <typeparam name="TApplication">The MAUI application type.</typeparam>
    /// <typeparam name="TResource">The resource type for localization.</typeparam>
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    public static MauiAppBuilder ConfigureServices<TApplication, TResource>(this MauiAppBuilder appBuilder)
        where TApplication : class, Microsoft.Maui.IApplication
        where TResource : class
    {
        AddFrameworkServices<TApplication, TResource>(appBuilder);

#if WINDOWS
        // WinUI needs a focus-visual and cursor pass on the shell controls that MAUI cannot express;
        // registering it here keeps that platform detail out of the applications.
        ISynergy.Framework.UI.Maui.Platforms.Windows.Extensions.ShellChromeStyler.Register();
#endif

        return appBuilder;
    }

    /// <summary>
    /// Registers the application context as <typeparamref name="TContext"/> and <see cref="IContext"/>.
    /// </summary>
    /// <typeparam name="TContext">The application context type.</typeparam>
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    public static MauiAppBuilder UseContext<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TContext>(this MauiAppBuilder appBuilder)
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
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    public static MauiAppBuilder UseCommonServices<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCommonServices>(this MauiAppBuilder appBuilder)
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
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    public static MauiAppBuilder UseExceptionHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TExceptionHandlerService>(this MauiAppBuilder appBuilder)
        where TExceptionHandlerService : class, IExceptionHandlerService
    {
        appBuilder.Services.TryAddSingleton<IExceptionHandlerService, TExceptionHandlerService>();
        return appBuilder;
    }

    /// <summary>
    /// Registers the settings service together with its local, roaming and global settings.
    /// </summary>
    /// <typeparam name="TSettingsService">The settings service type.</typeparam>
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    public static MauiAppBuilder UseSettings<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TSettingsService>(this MauiAppBuilder appBuilder)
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
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <param name="action">Additional service configuration action.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    /// <remarks>
    /// Trim- and AOT-safe: nothing is discovered by scanning. Register views, windows and view models explicitly in
    /// <paramref name="action"/> with <c>RegisterView</c>, <c>RegisterWindow</c> and <c>RegisterViewModel</c>.
    /// </remarks>
    public static MauiAppBuilder RegisterTypes(
        this MauiAppBuilder appBuilder,
        Action<MauiAppBuilder> action)
    {
        appBuilder.Services.RegisterHeadFrameworkTypes();

        action.Invoke(appBuilder);

        return appBuilder;
    }

    /// <summary>
    /// Scans <paramref name="assembly"/> for views, windows and view models, then invokes <paramref name="action"/>.
    /// </summary>
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <param name="action">Additional service configuration action.</param>
    /// <param name="assembly">The assembly to scan for ViewModels and Views.</param>
    /// <param name="assemblyFilter">A filter function for assembly names.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    [RequiresUnreferencedCode("Scans loaded assemblies for IView/IWindow/IViewModel implementors; not trim-compatible. Use the overload without assembly scanning when trimming.")]
    public static MauiAppBuilder RegisterTypes(
        this MauiAppBuilder appBuilder,
        Action<MauiAppBuilder> action,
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
        services.RegisterView(typeof(SingleSelectionView));
        services.RegisterView(typeof(MultipleSelectionView));
        services.RegisterWindow(typeof(Windows.MultipleSelectionWindow));
        services.RegisterWindow(typeof(Windows.NoteWindow));
        services.RegisterWindow(typeof(Windows.SingleSelectionWindow));
    }

    private static void AddFrameworkServices<TApplication, TResource>(MauiAppBuilder appBuilder)
        where TApplication : class, Microsoft.Maui.IApplication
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
        appBuilder.Services.TryAddSingleton<IPreferences>(s => Preferences.Default);
        appBuilder.Services.TryAddSingleton<IMigrationService, MigrationService>();

        appBuilder.Services.TryAddSingleton<IAuthenticationProvider, AuthenticationProvider>();

        appBuilder.Services.TryAddSingleton<ITokenStorageService, TokenStorageService>();
        appBuilder.Services.TryAddSingleton<IApplicationLifecycleService, ApplicationLifecycleService>();
        appBuilder.Services.TryAddSingleton<IDispatcherService, DispatcherService>();
        appBuilder.Services.TryAddSingleton<INavigationService, NavigationService>();
        appBuilder.Services.TryAddSingleton<IBladeViewHost, BladeViewHostRegistry>();
        appBuilder.Services.TryAddSingleton<INavigationHostRegistry, NavigationHostRegistry>();
        appBuilder.Services.TryAddSingleton<IBladeService, BladeService>();
        appBuilder.Services.TryAddSingleton<BladeHostViewModel>();
        appBuilder.Services.TryAddSingleton<IBusyService, BusyService>();
        appBuilder.Services.TryAddSingleton<IDialogService, DialogService>();
        appBuilder.Services.TryAddSingleton<IThemeService, ThemeService>();
        appBuilder.Services.TryAddSingleton<IClipboardService, ClipboardService>();
        appBuilder.Services.TryAddSingleton<IFileService<FileResult>, FileService>();
    }

    /// <summary>
    /// Registers the application with the MAUI hosting backend.
    /// </summary>
    /// <remarks>
    /// Every supported head uses Microsoft.Maui.Controls' own hosting (<c>UseMauiApp</c>); the wrapper
    /// keeps hosting out of the application's startup code, so consumers do not depend on the MAUI
    /// hosting entry point directly.
    /// <para>
    /// The wrapper also registers the CommunityToolkit MediaElement handlers (<c>UseMauiCommunityToolkitMediaElement</c>),
    /// because the framework's <c>LoadingView</c> renders a <c>MediaElement</c> for the splash video. Applications must
    /// not call <c>UseMauiCommunityToolkitMediaElement</c> themselves. On Android the registration is skipped below API 26,
    /// the minimum the toolkit supports; the splash video is then not rendered there.
    /// </para>
    /// </remarks>
    /// <typeparam name="TApplication">The MAUI application type.</typeparam>
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    public static MauiAppBuilder UseMauiAppForCurrentHead<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TApplication>(this MauiAppBuilder appBuilder)
        where TApplication : class, IApplication
    {
        var mauiAppBuilder = appBuilder.UseMauiApp<TApplication>();

#if ANDROID
        // UseMauiCommunityToolkitMediaElement is only supported on Android 26.0+ (CA1416).
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
            mauiAppBuilder = mauiAppBuilder.UseMauiCommunityToolkitMediaElement(false);
#else
        // Every other supported head meets the API's minimum OS version.
        mauiAppBuilder = mauiAppBuilder.UseMauiCommunityToolkitMediaElement(false);
#endif

        return mauiAppBuilder;
    }

    /// <summary>
    /// Registers the framework's default fonts with the app builder, then invokes an optional
    /// delegate for the consumer's own fonts. Framework fonts are registered first, so consumer
    /// fonts passed via <paramref name="configureFonts"/> take priority when aliases overlap.
    /// </summary>
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <param name="configureFonts">Optional delegate to register additional consumer fonts.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    public static MauiAppBuilder UseFonts(
        this MauiAppBuilder appBuilder,
        Action<IFontCollection>? configureFonts = null)
    {
        appBuilder.ConfigureFonts(fonts =>
        {
            fonts.AddFont("segoeui.ttf", "SegoeUI");
            fonts.AddFont("segoeuisb.ttf", "SegoeSemiBold");
            fonts.AddFont("segoeuib.ttf", "SegoeUIBold");
            fonts.AddFont("segoeuil.ttf", "SegoeUILight");
            fonts.AddFont("segoeuisl.ttf", "SegoeUISemiLight");
            fonts.AddFont("segoeuisb.ttf", "SegoeUISemiBold");
            fonts.AddFont("segoemdl2.ttf", "SegoeMdl2");
            fonts.AddFont("opensans-medium.ttf", "OpenSansMedium");
            fonts.AddFont("opensans-regular.ttf", "OpenSansRegular");
            fonts.AddFont("opensans-semibold.ttf", "OpenSansSemibold");
            fonts.AddFont("opendyslexic3-bold.ttf", "OpenDyslexic3-Bold");
            fonts.AddFont("opendyslexic3-regular.ttf", "OpenDyslexic3-Regular");
        });

        if (configureFonts is not null)
            appBuilder.ConfigureFonts(configureFonts);

        return appBuilder;
    }

    /// <summary>
    /// Registers the available theme colors. Each color is an option for the application's
    /// color picker or theme switcher. The full palette (secondary, tertiary, tinted grays)
    /// is always calculated dynamically from the color stored in <c>ILocalSettings.Color</c>,
    /// regardless of whether it appears in this list.
    /// </summary>
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <param name="configure">A delegate that adds hex color strings (e.g. "#0078D7") to the available list.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    public static MauiAppBuilder UseThemeColors(
        this MauiAppBuilder appBuilder,
        Action<IList<string>>? configure = null)
    {
        appBuilder.Services.Configure<ThemeColorOptions>(options =>
            configure?.Invoke(options.AvailableColors));
        return appBuilder;
    }

    /// <summary>
    /// Configures the list of cultures the application supports.
    /// English ("en") is always included automatically and serves as the default.
    /// </summary>
    /// <param name="appBuilder">The MAUI app builder.</param>
    /// <param name="configure">A delegate that adds cultures using the builder.</param>
    /// <returns>The configured <see cref="MauiAppBuilder"/>.</returns>
    public static MauiAppBuilder ConfigureSupportedCultures(
        this MauiAppBuilder appBuilder,
        Action<ISupportedCulturesBuilder> configure)
    {
        var builder = new SupportedCulturesBuilder();
        configure(builder);

        appBuilder.Services.Replace(ServiceDescriptor.Singleton<ISupportedCulturesService>(
            s => new SupportedCulturesService(builder.Build())));

        return appBuilder;
    }
}
