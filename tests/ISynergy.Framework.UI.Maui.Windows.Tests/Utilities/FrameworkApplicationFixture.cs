using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Options;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using System.Globalization;

namespace ISynergy.Framework.UI.Maui;

/// <summary>
/// Builds the framework's <see cref="ISynergy.Framework.UI.Application"/> from doubles, with its main window and no platform
/// handlers. Dialogs are shown by the real <see cref="UI.Services.DialogService"/>. Create, use and dispose it on the WinUI test thread.
/// </summary>
internal sealed partial class FrameworkApplicationFixture : IDisposable
{
    private sealed partial class TestApplication : ISynergy.Framework.UI.Application
    {
        protected override Task InitializeApplicationAsync() => Task.CompletedTask;

        protected override TitleBar? SetTitleBar(bool withClock = false) => null;
    }

    private sealed partial class CurrentApplicationReset : Microsoft.Maui.Controls.Application
    {
        public static void Clear() => Current = null;
    }

    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;
    private readonly CultureInfo? _defaultCulture = CultureInfo.DefaultThreadCurrentCulture;
    private readonly CultureInfo? _defaultUICulture = CultureInfo.DefaultThreadCurrentUICulture;
    private readonly ServiceProvider _provider;
    private readonly PlatformApplicationScope _platform;
    private readonly DialogService _dialogService;

    public FrameworkApplicationFixture()
    {
        var localSettings = new Mock<ILocalSettings>();
        localSettings.SetupGet(x => x.Language).Returns("en-US");
        var settings = new Mock<ISettingsService>();
        settings.SetupGet(x => x.LocalSettings).Returns(localSettings.Object);

        var busyService = new BusyService(Mock.Of<ILanguageService>());
        var commonServices = new Mock<ICommonServices>();
        commonServices.SetupGet(x => x.BusyService).Returns(busyService);

        Logger.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);

        _provider = new ServiceCollection()
            .AddOptions()
            .Configure<ApplicationFeatures>(_ => { })
            .AddSingleton(Logger.Object)
            .AddSingleton(ExceptionHandler.Object)
            .AddSingleton(commonServices.Object)
            .AddSingleton(settings.Object)
            .AddSingleton<IBusyService>(busyService)
            .AddSingleton(Mock.Of<IDialogService>())
            .AddSingleton(Mock.Of<INavigationService>())
            .AddSingleton(Mock.Of<IThemeService>())
            .AddSingleton(Mock.Of<IApplicationLifecycleService>())
            .AddSingleton(Mock.Of<IMessengerService>())
            .AddSingleton<IConfiguration>(new ConfigurationManager())
            .BuildServiceProvider();
        _platform = new PlatformApplicationScope(_provider);

        _dialogService = new DialogService(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            localSettings.Object,
            ExceptionHandler.Object,
            Mock.Of<ILanguageService>());

        Application = new TestApplication();
        Window = CreateWindow();
    }

    public Mock<IExceptionHandlerService> ExceptionHandler { get; } = new();

    public Mock<ILogger<ISynergy.Framework.UI.Application>> Logger { get; } = new();

    public ISynergy.Framework.UI.Application Application { get; }

    public Microsoft.Maui.Controls.Window Window { get; private set; }

    /// <summary>
    /// Lets the application create its main window, as MAUI does at startup.
    /// </summary>
    public Microsoft.Maui.Controls.Window CreateWindow() =>
        Window = (Microsoft.Maui.Controls.Window)((IApplication)Application).CreateWindow(null);

    /// <summary>
    /// Shows a dialog whose view model runs <paramref name="onClose"/> in CloseAsync.
    /// </summary>
    public Mock<IViewModelDialog<DialogEntity>> ShowDialog(Func<Mock<IViewModelDialog<DialogEntity>>, Task> onClose)
    {
        var viewModel = new Mock<IViewModelDialog<DialogEntity>>();
        viewModel.SetupProperty(x => x.Title, "Dialog");
        viewModel.Setup(x => x.CloseAsync()).Returns(() => onClose(viewModel));

        // Without platform handlers the dialog is on the modal stack when the call returns.
        _ = _dialogService.ShowDialogAsync(new ISynergy.Framework.UI.Controls.Window(), viewModel.Object);
        Assert.HasCount(1, Window.Navigation.ModalStack);

        return viewModel;
    }

    /// <summary>
    /// The CloseAsync of a view model that closes.
    /// </summary>
    public static Task RaiseClosed(Mock<IViewModelDialog<DialogEntity>> viewModel)
    {
        viewModel.Raise(x => x.Closed += null, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public int CountLogEntries(LogLevel level) =>
        Logger.Invocations.Count(x => x.Method.Name == nameof(ILogger.Log) && x.Arguments[0] is LogLevel entry && entry == level);

    public bool HasLogEntry(LogLevel level, string text) =>
        Logger.Invocations.Any(x => x.Method.Name == nameof(ILogger.Log) && x.Arguments[0] is LogLevel entry && entry == level
            && x.Arguments[2]?.ToString()?.Contains(text, StringComparison.Ordinal) == true);

    public void Dispose()
    {
        Application.Dispose();
        CurrentApplicationReset.Clear();
        _dialogService.Dispose();
        _platform.Dispose();
        _provider.Dispose();

        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
        CultureInfo.DefaultThreadCurrentCulture = _defaultCulture;
        CultureInfo.DefaultThreadCurrentUICulture = _defaultUICulture;
    }
}
