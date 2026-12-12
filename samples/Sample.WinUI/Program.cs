using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.OpenTelemetry.Extensions;
using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Hosting;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sample.Abstractions.Services;
using Sample.Diagnostics;
using Sample.Licensing;
using Sample.Extensions;
using Sample.OpenTelemetry;
using Sample.Services;
using System.Diagnostics;
using System.Reflection;

namespace Sample;

public static class Program
{
    [STAThread] // Required for WinUI apps
    public static Task Main(string[] args)
    {
        // Opt-in: logs only when SAMPLE_DIAGNOSTIC_LOG names a file (Diagnostics/StartupDiagnostics.cs).
        StartupDiagnostics.Enable();

        // Syncfusion license key from the process environment only; registered before any Syncfusion control exists.
        // Only the outcome is logged, never the key.
        StartupDiagnostics.Milestone(SyncfusionLicensing.RegisterFromEnvironment()
            ? "syncfusion license key registered"
            : "syncfusion license key not set");

        var builder = new WindowsAppSdkHostBuilder<App>();
        var mainAssembly = Assembly.GetAssembly(typeof(App)) ?? throw new InvalidOperationException("Unable to load main assembly");
        var infoService = new InfoService();
        infoService.LoadAssembly(mainAssembly);

        var resourceStream = mainAssembly.GetManifestResourceStream($"{mainAssembly.GetName().Name}.appsettings.json")
            ?? throw new InvalidOperationException("Unable to load appsettings resource");
        builder.Configuration.AddJsonStream(resourceStream);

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

        builder
            .ConfigureServices<App, Properties.Resources>()
            .UseContext<Context>()
            .UseCommonServices<CommonServices>()
            .UseExceptionHandler<ExceptionHandlerService>()
            .UseSettings<SettingsService>()
            .RegisterTypes(appBuilder =>
            {
                appBuilder.Services.TryAddSingleton<IAuthenticationService, AuthenticationService>();
                appBuilder.Services.TryAddSingleton<ICameraService, CameraService>();
                appBuilder.Services.TryAddSingleton<ApplicationMonitor>();

                // Views, windows and view models are registered explicitly, not by assembly scanning, so the
                // trimmer keeps them. Extensions/SampleServiceCollectionExtensions.cs lists them all.
                appBuilder.Services.RegisterSampleTypes();
            })
            .ConfigureSupportedCultures(cultures =>
            {
                cultures.AddCulture("nl");
                cultures.AddCulture("de");
                cultures.AddCulture("fr");
                cultures.AddCulture("ar");
            })
            //.UseThemeColors(colors => colors.Add("#0078D4"))
            .ConfigureSingleInstance()
            .ConfigureActivationHandlers(e =>
            {
                foreach (var arg in e.EnsureNotNull().Where(arg => !string.IsNullOrEmpty(arg)))
                    Debug.WriteLine(string.Format("Environment: {0}", arg));
            }, async p =>
            {
                if (!string.IsNullOrEmpty(p.Uri?.Query))
                    Debug.WriteLine(string.Format("Protocol: {0}", p.Uri.Query));
            }, async l =>
            {
                if (!string.IsNullOrEmpty(l.Arguments))
                    Debug.WriteLine(string.Format("Launch: {0}", l.Arguments));
            });

        // BuildWithoutDiagnostics: Build() emits HostBuilding/HostBuilt, whose listeners read payloads by reflection
        // (not trim-safe). Nothing in this app listens to them.
        var app = builder.BuildWithoutDiagnostics();

        return app.StartAsync();
    }
}