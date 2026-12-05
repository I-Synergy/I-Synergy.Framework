using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using HostOptions = ISynergy.Framework.UI.Options.HostOptions;

namespace ISynergy.Framework.UI.Hosting;

/// <summary>
/// A program initialization utility.
/// </summary>
public sealed class WindowsAppSdkHostBuilder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TApp> : IHostApplicationBuilder
    where TApp : Application, new()
{
    private readonly ConfigurationManager _configuration = new();
    private readonly ServiceCollection _services = new();
    private readonly HostingEnvironment _hostingEnvironment;
    private IServiceProviderFactory<IServiceCollection> _serviceProviderFactory = new DefaultServiceProviderFactory();
    private bool _hostBuilt;
    private readonly PhysicalFileProvider _defaultProvider;

    /// <inheritdoc />
    public IDictionary<object, object> Properties { get; } = new Dictionary<object, object>();

    /// <inheritdoc />
    public IConfigurationManager Configuration => _configuration;

    /// <inheritdoc />
    public IHostEnvironment Environment => _hostingEnvironment;

    /// <inheritdoc />
    public ILoggingBuilder Logging { get; }

    /// <inheritdoc />
    public IMetricsBuilder Metrics { get; }

    /// <inheritdoc />
    public IServiceCollection Services => _services;

    /// <summary>
    /// Initializes a new instance of <see cref="WindowsAppSdkHostBuilder{TApp}"/>.
    /// </summary>
    public WindowsAppSdkHostBuilder()
    {
        _hostingEnvironment = new HostingEnvironment
        {
            ApplicationName = Assembly.GetEntryAssembly()?.GetName().Name ?? string.Empty,
            EnvironmentName = System.Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? Environments.Production,
            ContentRootPath = AppContext.BaseDirectory,
        };
        _hostingEnvironment.ContentRootFileProvider = _defaultProvider = new PhysicalFileProvider(_hostingEnvironment.ContentRootPath);

        _services.AddSingleton<TApp>();
#pragma warning disable CS0618
        _services.AddSingleton<IHostingEnvironment>(_hostingEnvironment);
#pragma warning restore CS0618
        _services.AddSingleton<IHostEnvironment>(_hostingEnvironment);
        _services.AddSingleton<IConfiguration>(_ => _configuration);
#pragma warning disable CS0618
        _services.AddSingleton(s => (IApplicationLifetime)s.GetService<IHostApplicationLifetime>()!);
#pragma warning restore CS0618
        _services.AddSingleton<IHostApplicationLifetime, ApplicationLifetime>();
        _services.AddSingleton<IHostLifetime, ConsoleLifetime>();
        _services.AddOptions().Configure<HostOptions>(options => options.Initialize(_configuration));
        _services.AddLogging();

        Logging = new LoggingBuilder(_services);
        Metrics = new MetricsBuilder(_services);
    }

    /// <inheritdoc />
    public void ConfigureContainer<TContainerBuilder>(
        IServiceProviderFactory<TContainerBuilder> factory,
        Action<TContainerBuilder>? configure = null)
        where TContainerBuilder : notnull
    {
        if (factory is IServiceProviderFactory<IServiceCollection> spf)
        {
            _serviceProviderFactory = spf;
        }
    }

    /// <summary>
    /// Builds and returns an initialized <see cref="IHost"/>. This can only be called once.
    /// </summary>
    [RequiresUnreferencedCode("Emits the HostBuilding/HostBuilt diagnostic events, whose payloads listeners read by reflection; use BuildWithoutDiagnostics when trimming.")]
    public IHost Build() => BuildHost(WriteDiagnostic);

    /// <summary>
    /// Builds the host without emitting the <c>HostBuilding</c> and <c>HostBuilt</c> diagnostic events. Trim- and AOT-safe.
    /// </summary>
    /// <returns>The built host.</returns>
    public IHost BuildWithoutDiagnostics() => BuildHost(null);

    private IHost BuildHost(Action<DiagnosticSource, string, object>? writeDiagnostic)
    {
        if (_hostBuilt)
            throw new InvalidOperationException("Build can only be called once.");

        _hostBuilt = true;

        using var diagnosticListener = new DiagnosticListener("Microsoft.Extensions.Hosting");
        const string hostBuildingEventName = "HostBuilding";
        const string hostBuiltEventName = "HostBuilt";

        if (writeDiagnostic is not null && diagnosticListener.IsEnabled() && diagnosticListener.IsEnabled(hostBuildingEventName))
            writeDiagnostic(diagnosticListener, hostBuildingEventName, this);

        _services.AddSingleton<IHost>(sp => new WindowsAppSdkHost<TApp>(
            sp,
            _hostingEnvironment,
            _defaultProvider,
            sp.GetRequiredService<IHostApplicationLifetime>(),
            sp.GetRequiredService<ILogger<WindowsAppSdkHost<TApp>>>(),
            sp.GetRequiredService<IHostLifetime>(),
            sp.GetRequiredService<IOptions<HostOptions>>()));

        var containerBuilder = _serviceProviderFactory.CreateBuilder(_services);

        var serviceProvider = _serviceProviderFactory.CreateServiceProvider(containerBuilder)
            ?? throw new InvalidOperationException("Service provider factory returned null.");

        _ = serviceProvider.GetService<IConfiguration>();

        var host = serviceProvider.GetRequiredService<IHost>();

        if (writeDiagnostic is not null && diagnosticListener.IsEnabled() && diagnosticListener.IsEnabled(hostBuiltEventName))
            writeDiagnostic(diagnosticListener, hostBuiltEventName, host);

        return host;
    }

    [RequiresUnreferencedCode("DiagnosticSource payloads are read by reflection in the listener; use BuildWithoutDiagnostics when trimming.")]
    private static void WriteDiagnostic(DiagnosticSource diagnosticSource, string name, object value) =>
        diagnosticSource.Write(name, value);

    private sealed class LoggingBuilder(IServiceCollection services) : ILoggingBuilder
    {
        public IServiceCollection Services { get; } = services;
    }

    private sealed class MetricsBuilder(IServiceCollection services) : IMetricsBuilder
    {
        public IServiceCollection Services { get; } = services;
    }
}
