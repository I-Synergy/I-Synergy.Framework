using CommunityToolkit.Maui;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.OpenTelemetry.Extensions;
using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
#if DEBUG
using Microsoft.Maui.DevFlow.Agent;
#endif
using Microsoft.Maui.LifecycleEvents;
using Sample.Abstractions.Services;
using Sample.Diagnostics;
using Sample.Licensing;
using Sample.Extensions;
using Sample.OpenTelemetry;
using Sample.Services;
using Syncfusion.Maui.Core.Hosting;
using System.Reflection;



namespace Sample;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // Opt-in: only logs when SAMPLE_DIAGNOSTIC_LOG names a file (see Diagnostics/StartupDiagnostics.cs).
        StartupDiagnostics.Enable();

        // Syncfusion license key from the process environment only; registered before any Syncfusion control exists.
        // Only the outcome is logged, never the key.
        StartupDiagnostics.Milestone(SyncfusionLicensing.RegisterFromEnvironment()
            ? "syncfusion license key registered"
            : "syncfusion license key not set");

        var builder = MauiApp.CreateBuilder();

        var mainAssembly = Assembly.GetAssembly(typeof(App)) ?? throw new InvalidOperationException("Unable to load main assembly");
        var infoService = new InfoService();
        infoService.LoadAssembly(mainAssembly);

        var configBuilder = new ConfigurationBuilder();
        var stream = mainAssembly.GetManifestResourceStream("Sample.appsettings.json") ?? throw new InvalidOperationException("Unable to load appsettings resource");
        configBuilder.AddJsonStream(stream);

        // Priority: command-line args > env var > Production default
        var environment = ApplicationExtensions.TryGetEnvironmentFromLaunchArgs()
            ?? Environment.GetEnvironmentVariable("Environment")
            ?? Environments.Production;

        var environment_stream = mainAssembly.GetManifestResourceStream($"Sample.appsettings.{environment}.json") ?? throw new InvalidOperationException("Unable to load appsettings resource");
        configBuilder.AddJsonStream(environment_stream);

        var config = configBuilder.Build();

        builder
            .Configuration
            .AddConfiguration(config);

        builder.Logging
            .AddTelemetry(
                builder,
                infoService,
                tracerProviderBuilderAction: (tracing) =>
                {
                    // Additional custom tracer provider configuration can be added here
                },
                meterProviderBuilderAction: (metrics) =>
                {
                    // Additional custom meter provider configuration can be added here
                },
                loggerProviderBuilderAction: (logger) =>
                {
                    // Additional custom logger provider configuration can be added here
                })
            .AddOtlpExporter();

        var mauiBuilder = builder
            // The framework picks the hosting backend for the current head.
            .UseMauiAppForCurrentHead<App>();

#if ANDROID
        // UseMauiCommunityToolkitMediaElement is only supported on Android 26.0+ (CA1416).
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
            mauiBuilder = mauiBuilder.UseMauiCommunityToolkitMediaElement(false);
#else
        // Every other supported head meets the API's minimum OS version.
        mauiBuilder = mauiBuilder.UseMauiCommunityToolkitMediaElement(false);
#endif

        mauiBuilder
            .UseFonts(fonts =>
            {
                fonts.AddFont("FontAwesomeRegular.otf", "fontawesome");
                fonts.AddFont("FluentSystemIconsRegular.ttf", FluentUI.FontFamily);
                fonts.AddFont("Figtree-Regular.ttf", "Figtree");
                fonts.AddFont("Figtree-Medium.ttf", "FigtreeMedium");
                fonts.AddFont("Figtree-SemiBold.ttf", "FigtreeSemiBold");
                fonts.AddFont("Figtree-Bold.ttf", "FigtreeBold");
            })
            .ConfigureServices<App, Context, CommonServices, ExceptionHandlerService, SettingsService, Properties.Resources>(appBuilder =>
            {
                appBuilder.Services.TryAddSingleton<IAuthenticationService, AuthenticationService>();
                appBuilder.Services.TryAddSingleton<ICameraService, CameraService>();
                appBuilder.Services.TryAddSingleton<ApplicationMonitor>();
                appBuilder.Services.AddSingleton<ShellAccentTokens>();

                // Views, windows and view models are registered explicitly, not by assembly scanning, so the
                // trimmer keeps them. Extensions/SampleServiceCollectionExtensions.cs lists them all.
                appBuilder.Services.RegisterSampleTypes();
            })
            // Windows-only activation plumbing (single instance, protocol/launch arguments); the
            // framework no-ops on the other heads.
            .ConfigureActivationDiagnostics()
            .ConfigureSupportedCultures(cultures =>
            {
                cultures.AddCulture("nl");
                cultures.AddCulture("de");
                cultures.AddCulture("fr");
                cultures.AddCulture("ar");
            })
            .ConfigureSyncfusionCore()
            ;


#if DEBUG
        builder.AddMauiDevFlowAgent();
#endif

        return builder.Build();
    }

}
