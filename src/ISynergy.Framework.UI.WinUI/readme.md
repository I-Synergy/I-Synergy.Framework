# I-Synergy Framework UI WinUI

Modern Windows UI framework for building next-generation Windows applications with WinUI 3. This package provides a complete WinUI implementation of the I-Synergy Framework UI services, controls, and patterns for Windows 10+ and Windows 11.

[![NuGet](https://img.shields.io/nuget/v/I-Synergy.Framework.UI.WinUI.svg)](https://www.nuget.org/packages/I-Synergy.Framework.UI.WinUI/)
[![License](https://img.shields.io/github/license/I-Synergy/I-Synergy.Framework)](https://github.com/I-Synergy/I-Synergy.Framework/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-blue.svg)](https://dotnet.microsoft.com/download)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2B-blue.svg)](https://docs.microsoft.com/windows/apps/winui/)

## Features

- **WinUI 3 support** for Windows 10 (26100+) and Windows 11
- **Modern Fluent Design** with Mica, Acrylic, and Material effects
- **Dialog service** with ContentDialog and MessageDialog support
- **Navigation service** with Frame-based navigation
- **Theme service** with dynamic accent colors and Fluent theming
- **File service** with modern file pickers
- **Clipboard service** for Windows clipboard operations
- **Camera service** for camera and photo capture
- **Update service** for application updates
- **Custom controls** (BladeView, Console, ImageBrowser, Menu, Tiles, ErrorPresenter, SplashScreen)
- **Behaviors** using CommunityToolkit.WinUI.Behaviors
- **40+ dynamic theme palettes** with modern Fluent Design styles
- **Native Windows 11 integration** with title bar customization

## Installation

Install the package via NuGet:

```bash
dotnet add package I-Synergy.Framework.UI.WinUI
```

## Quick Start

### 1. Configure Application

Setup your WinUI 3 application with I-Synergy Framework:

```csharp
using ISynergy.Framework.UI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;

public partial class App : Application
{
    private IHost _host;
    private Microsoft.UI.Xaml.Window _window;

    public App()
    {
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        _host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                // Core services
                services.AddSingleton<ILanguageService, LanguageService>();
                services.AddSingleton<IMessengerService, MessengerService>();
                services.AddSingleton<IBusyService, BusyService>();

                // WinUI services
                services.AddSingleton<IDialogService, DialogService>();
                services.AddSingleton<INavigationService, NavigationService>();
                services.AddSingleton<IThemeService, ThemeService>();
                services.AddSingleton<IFileService<FileResult>, FileService>();
                services.AddSingleton<IClipboardService, ClipboardService>();
                services.AddSingleton<ICameraService, CameraService>();
                services.AddSingleton<IUpdateService, UpdateService>();

                // ViewModels
                services.AddTransient<MainViewModel>();
                services.AddTransient<ShellViewModel>();
            })
            .Build();

        await _host.StartAsync();

        // Apply theme
        var themeService = _host.Services.GetRequiredService<IThemeService>();
        themeService.ApplyTheme();

        // Create and activate window
        _window = _host.Services.GetRequiredService<MainWindow>();
        _window.Activate();
    }
}
```

#### Trimming: register views, windows and view models explicitly

The `ConfigureServices` overload that takes an assembly and a filter finds views, windows and view models by scanning
assemblies at run time. **That overload does not support full trimming.** The trimmer cannot see types that only the
scan refers to, so it removes their constructors, and a fully trimmed app fails at start. Use the overload without the
assembly arguments and register each `IView`, `IWindow` and `IViewModel` explicitly:

```csharp
var builder = new WindowsAppSdkHostBuilder<App>();

builder
    .ConfigureServices<App, Resources>()
    .UseContext<Context>()
    .UseCommonServices<CommonServices>()
    .UseExceptionHandler<ExceptionHandlerService>()
    .UseSettings<SettingsService>()
    .RegisterTypes(appBuilder =>
    {
        // Register additional services here
        appBuilder.Services.AddScoped<IProductService, ProductService>();

        // Register every view, window and view model explicitly
        appBuilder.Services.RegisterViewModel(typeof(MainViewModel));
        appBuilder.Services.RegisterView(typeof(ProductListView));
        appBuilder.Services.RegisterWindow(typeof(NoteWindow));
    });
```

`RegisterTypes` registers the framework's own views, windows and view models (dialogs, selection views, splash
screen). Your application registers its own. `samples/Sample.WinUI/Extensions/SampleServiceCollectionExtensions.cs`
lists a complete application, and `SampleRegistrationParityTests` shows how to check that the list matches what
scanning would find.

### 2. Create XAML Windows with ViewModels

```xml
<Window x:Class="MyApp.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
        xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
        mc:Ignorable="d">

    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>

        <!-- Navigation Bar -->
        <Grid Grid.Row="0" Background="{ThemeResource SystemControlAcrylicElementBrush}">
            <CommandBar>
                <AppBarButton Icon="Add" Label="New" Command="{Binding NewCommand}"/>
                <AppBarButton Icon="OpenFile" Label="Open" Command="{Binding OpenCommand}"/>
                <AppBarButton Icon="Save" Label="Save" Command="{Binding SaveCommand}"/>
                <AppBarSeparator/>
                <AppBarButton Icon="Setting" Label="Settings" Command="{Binding SettingsCommand}"/>
            </CommandBar>
        </Grid>

        <!-- Content -->
        <Frame Grid.Row="1"
               x:Name="MainFrame"/>

        <!-- Status Bar -->
        <Grid Grid.Row="2" Background="{ThemeResource SystemControlAcrylicElementBrush}">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*"/>
                <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>

            <TextBlock Grid.Column="0"
                       Text="{Binding StatusMessage}"
                       Margin="12,8"
                       VerticalAlignment="Center"/>

            <ProgressRing Grid.Column="1"
                          Width="20" Height="20"
                          Margin="12,8"
                          IsActive="{Binding BusyService.IsBusy}"/>
        </Grid>
    </Grid>
</Window>
```

```csharp
using Microsoft.UI.Xaml;

public sealed partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        DataContext = viewModel;
    }
}
```

### 3. Use Dialog Service

```csharp
using ISynergy.Framework.Mvvm.ViewModels;
using ISynergy.Framework.Mvvm.Commands;

public class ProductViewModel : ViewModel
{
    private readonly IProductService _productService;

    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }

    public ProductViewModel(
        ICommonServices commonServices,
        IProductService productService,
        ILogger<ProductViewModel> logger)
        : base(commonServices, logger)
    {
        _productService = productService;

        SaveCommand = new AsyncRelayCommand(SaveAsync, CanSave);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync);
    }

    private bool CanSave() => !string.IsNullOrEmpty(Name) && IsValid;

    private async Task SaveAsync()
    {
        try
        {
            CommonServices.BusyService.StartBusy("Saving product...");

            await _productService.SaveAsync(Product);

            await CommonServices.DialogService.ShowInformationAsync(
                "Product saved successfully",
                "Success");
        }
        catch (Exception ex)
        {
            await CommonServices.DialogService.ShowErrorAsync(ex, "Error");
        }
        finally
        {
            CommonServices.BusyService.StopBusy();
        }
    }

    private async Task DeleteAsync()
    {
        var result = await CommonServices.DialogService.ShowMessageAsync(
            "Are you sure you want to delete this product?",
            "Confirm Delete",
            MessageBoxButtons.YesNo,
            defaultResult: MessageBoxResults.No);

        if (result == MessageBoxResults.Yes)
        {
            await _productService.DeleteAsync(Product.Id);
            await CommonServices.NavigationService.GoBackAsync();
        }
    }

    // Show custom ContentDialog
    private async Task EditSettingsAsync()
    {
        await CommonServices.DialogService
            .ShowDialogAsync<SettingsDialog, SettingsViewModel, Settings>();
    }
}
```

### 4. Camera Service

```csharp
using ISynergy.Framework.Mvvm.Abstractions.Services;

public class ProfileViewModel : ViewModel
{
    private readonly ICameraService _cameraService;

    public AsyncRelayCommand TakePhotoCommand { get; }
    public AsyncRelayCommand PickPhotoCommand { get; }

    public BitmapImage ProfileImage
    {
        get => GetValue<BitmapImage>();
        set => SetValue(value);
    }

    public ProfileViewModel(
        ICommonServices commonServices,
        ICameraService cameraService,
        ILogger<ProfileViewModel> logger)
        : base(commonServices, logger)
    {
        _cameraService = cameraService;

        TakePhotoCommand = new AsyncRelayCommand(TakePhotoAsync);
        PickPhotoCommand = new AsyncRelayCommand(PickPhotoAsync);
    }

    private async Task TakePhotoAsync()
    {
        var photo = await _cameraService.TakePhotoAsync();

        if (photo is not null)
        {
            var bitmapImage = new BitmapImage();
            using (var stream = await photo.OpenReadAsync())
            {
                await bitmapImage.SetSourceAsync(stream.AsRandomAccessStream());
            }
            ProfileImage = bitmapImage;
        }
    }

    private async Task PickPhotoAsync()
    {
        var photo = await _cameraService.PickPhotoAsync();

        if (photo is not null)
        {
            var bitmapImage = new BitmapImage();
            using (var stream = await photo.OpenReadAsync())
            {
                await bitmapImage.SetSourceAsync(stream.AsRandomAccessStream());
            }
            ProfileImage = bitmapImage;
        }
    }
}
```

## Custom Controls

### BladeView

```xml
<controls:BladeView ItemsSource="{x:Bind ViewModel.Blades, Mode=OneWay}"
                    Anchor="Auto"
                    BladeSpacing="10" />
```

`BladeView` renders a backdrop plus a horizontal `ListBox` of blade cards and keeps only the newest blade interactive; every earlier card is dimmed to `DisabledOpacity`.

- `ItemsSource` — the blade views to host, in opening order.
- `Anchor` — `BladeViewAnchor`, default `Auto`: the *logical* edge the pane is anchored to (`Auto` resolves to `End`, i.e. the right edge in a left-to-right culture).
- `BladeAlignment` — read-only, resolved physical `HorizontalAlignment` published by the control. It is already mirrored for right-to-left, is consumed by the control template, and must never be hardcoded in XAML.
- `HorizontalBladeAlignment` — the left-to-right *intent* (`Right` by default). It is only used as the base value that `BladeAlignment` mirrors when `Anchor` is `Auto`; prefer `Anchor` for new call sites.
- `DisabledOpacity` (`0.75`), `BladeSpacing` (`10`), `InnerPadding` (`8`), `BladeHeight`, `AutoCollapseThreshold`, `Orientation`.

Blades are opened through `IBladeService.OpenBladeAsync<TBladeViewModel, TEntity>(owner, ...)`; the owner view model implements `IViewModelBladeView` (`Blades`, `IsPaneVisible`).
Here the shell itself is the owner (`BaseShellViewModel : ViewModelBladeView<NavigationItem>`), so its `BladeView` hosts every shell-level blade — the sample opens Settings exactly that way.

### ImageBrowser

```xml
<controls:ImageBrowser Images="{x:Bind ViewModel.ProductImages, Mode=OneWay}"
                       SelectedImage="{x:Bind ViewModel.SelectedImage, Mode=TwoWay}"
                       AllowAdd="True"
                       AllowRemove="True" />
```

### SplashScreen

```xml
<controls:SplashScreen x:Class="MyApp.CustomSplashScreen"
                       Logo="/Assets/logo.png"
                       Message="Loading application..."
                       ShowProgress="True" />
```

### 5. Live Localization with Indexer Binding

Bind to `LocalizedStrings.Default` indexer for automatic language switching at runtime:

```csharp
// In code-behind or ViewModel
public sealed partial class MainWindow : Window
{
    public LocalizedStrings Strings => LocalizedStrings.Default;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
    }
}
```

```xml
<!-- In XAML (WinUI does not support x:Static, so bind through property) -->
<TextBlock Text="{x:Bind Strings[WelcomeMessage], Mode=OneWay}" />
<TextBlock Text="{x:Bind Strings[GreetingText], Mode=OneWay}" />
```

When language changes:

```csharp
var newCulture = new CultureInfo("es-ES");
newCulture.ApplyCulture();  // Triggers PropertyChanged("Item[]") on LocalizedStrings.Default
```

All bound controls automatically update with new translations.

**Note**: WinUI 3 does not support `x:Static` markup extension (a XAML 2009 feature). Use the property-binding workaround shown above, or store `LocalizedStrings.Default` in a public property.

### Right-to-left

The app content is mirrored through XAML `FlowDirection`, not through the native window style:

- The window root receives `FlowDirection` in `Application.OnLaunched` from `LocalSettings.Language`, so every page inherits it.
- `NavigationService.SetWindowContent` re-applies it from `CultureInfo.CurrentUICulture` for window-level pages, because a page assigned as the window content is a new root and does not inherit.
- The native `WS_EX_LAYOUTRTL` window style is still applied, but only for the non-client area (caption buttons and native title text); the XAML content is composed outside GDI and is mirrored by `FlowDirection`.
- `FrameworkElementExtensions.ApplyFlowDirection` accepts a nullable culture name; `null` or whitespace means left-to-right.

Blading follows the logical anchor: `Anchor` is `Start`/`End`/`Auto`, `BladeView` resolves the physical edge with `BladePlacement`, forces its `ListBox` to `LeftToRight` so the alignment is physical, and mirrors each card's content through `FlowDirection`.

## Fluent Design Integration

WinUI 3 provides modern Fluent Design features:

```xml
<!-- Mica Material -->
<Grid Background="{ThemeResource ApplicationPageBackgroundThemeBrush}">
    <!-- Mica is automatically applied to window background -->
</Grid>

<!-- Acrylic Brush -->
<Grid Background="{ThemeResource SystemControlAcrylicWindowBrush}">
    <!-- Acrylic transparent effect -->
</Grid>

<!-- Reveal Highlight -->
<Button Style="{StaticResource AccentButtonStyle}"
        Content="Click Me">
    <!-- Automatic reveal highlight on hover -->
</Button>

<!-- Shadow -->
<Border CornerRadius="8"
        Shadow="{StaticResource SharedShadow}">
    <Image Source="/Assets/image.png"/>
</Border>
```

## Enum Descriptions

`EnumToStringConverter` (with an enum type parameter, or from the value's own type) and `EnumToDescriptionConverter` reach
the enum as `System.Enum`. They show the attribute text only for enum types registered with
`EnumTypeRegistry.Register<TEnum>()` (namespace `ISynergy.Framework.Core.Utilities`). Register each such enum once at startup;
the smoke app checks this under Native AOT, and `Core.Tests` checks it on JIT. An unregistered enum shows its member name, with no warning. `Themes` is
registered by the framework. `EnumToArrayConverter` and the `EnumCollection` markup extension do not read the attribute: they
translate the member name through the language service.

```csharp
EnumTypeRegistry.Register<OrderStatus>();
```

## Theme Support

The WinUI framework includes 40+ built-in theme palettes with modern Fluent Design:

```csharp
using ISynergy.Framework.Mvvm.Abstractions.Services;

// Theme is automatically applied on startup
// Accent color is synchronized with Windows system accent

// Light/dark switching is built into the shell: ThemeCommand toggles through IThemeService.
// Language, theme and accent color are selected in your own settings blade/page.
```

## Title Bar Customization

Customize the Windows 11 title bar:

```csharp
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Extend content into title bar
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        // Customize title bar colors
        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            var titleBar = AppWindow.TitleBar;
            titleBar.BackgroundColor = Colors.Transparent;
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(25, 255, 255, 255);
        }
    }
}
```

## Behaviors

Using CommunityToolkit.WinUI.Behaviors:

```xml
<Page xmlns:interactivity="using:Microsoft.Xaml.Interactivity"
      xmlns:behaviors="using:CommunityToolkit.WinUI.Behaviors">

    <TextBox>
        <interactivity:Interaction.Behaviors>
            <behaviors:FocusBehavior />
        </interactivity:Interaction.Behaviors>
    </TextBox>

    <ListView ItemsSource="{x:Bind Items}">
        <interactivity:Interaction.Behaviors>
            <behaviors:SelectAllBehavior />
        </interactivity:Interaction.Behaviors>
    </ListView>
</Page>
```

## Best Practices

> [!TIP]
> Use **x:Bind** instead of Binding for better performance in WinUI 3.

> [!IMPORTANT]
> Always test on both Windows 10 and Windows 11 for compatibility.

> [!NOTE]
> WinUI 3 apps use a separate process from Windows Shell, providing better isolation and stability.

### Performance

- Use x:Bind for compiled bindings
- Implement virtualization for large lists
- Use Mica/Acrylic sparingly for performance
- Dispose resources properly
- Leverage hardware acceleration

### Windows 11 Features

- Use Mica material for window backgrounds
- Customize title bar with Windows 11 styles
- Implement snap layouts support
- Use rounded corners for modern look
- Leverage system accent color

## Dependencies

- **I-Synergy.Framework.UI** - Base UI abstractions
- **Microsoft.WindowsAppSDK** - Windows App SDK
- **CommunityToolkit.WinUI.Behaviors** - WinUI behaviors
- **Microsoft.Extensions.Configuration.Json** - Configuration
- **Microsoft.Extensions.Hosting** - Application hosting

## Trimming Support

Trimming support is claimed only for what has been published with `TrimMode=full` and run successfully. The evidence is the
trim smoke app `tests/ISynergy.Framework.UI.WinUI.TrimSmokeTests`, which runs the shared scenarios trimmed and untrimmed,
and `scripts/Invoke-TrimSmoke.ps1`, which publishes, checks and runs it.

| Platform | Configuration | Status |
|---|---|---|
| Windows | `net11.0-windows10.0.26100.0`, `win-x64`, unpackaged, self-contained, `TrimMode=full` | **Verified locally**, last run 29/29 scenarios, exit 0, before the final enum-description change (2026-12-05). Not re-run on the final code, which has 30 scenarios. Earlier, 2026-12-04, before the selection views moved to `x:Bind`: trimmed 23/23, untrimmed control 23/23, 0 ILLink warnings from any origin. The untrimmed control has not been re-run on the final code |
| Windows | `net11.0-windows10.0.26100.0`, `win-x64`, unpackaged, self-contained, `PublishAot=true` | **Verified locally** (2026-12-05): 100 of 100 launches of one Native AOT publish passed 35/35 scenarios, exit 0 (after an intermittent early exit in the smoke app itself was fixed). Not marked `IsAotCompatible`; see [Native AOT Support](#native-aot-support) |
| Windows | `net10.0-windows10.0.26100.0` | Not tested |
| Windows | `x86`, `arm64` | Not tested |
| Android, iOS, Mac Catalyst | not a WinUI target | Not applicable |

Versions used for the verified run: .NET SDK 11.0.100 (`global.json`), Microsoft.WindowsAppSDK 2.7.0, Microsoft.Windows.SDK.BuildTools
10.0.28000.3231. The CI job `trim-smoke` in `.github/workflows/ci.yml` runs the same script on a Windows runner. **CI has not
yet run green**, so it is not evidence of support yet. Run the verification locally with:

```powershell
pwsh -NoProfile -File scripts/Invoke-TrimSmoke.ps1 -Head WinUI
```

Requirements for a trimmed app that uses this library (each one was needed by the smoke app):

- **Register views, windows and view models explicitly.** The `ConfigureServices` overload that takes an assembly and a filter
  scans assemblies and **does not support full trimming**. Use the overload without the assembly arguments (see above).
- **The application class is a XAML `Application` that calls `InitializeComponent()`.** The XAML compiler then emits the type
  metadata that runtime XAML needs to resolve the library's own types (`LanguageResource`, `View`). A code-only application
  does not get that metadata.
- **Define the default styles the library refers to in the application resources.** `DialogService` and `NoteWindow` use
  `DefaultDialogButtonStyle` (`ThemeResource`), and `NoteWindow` uses `DefaultNoteTextBoxStyle` (`StaticResource`). The library
  does not define them. `DefaultNoteTextBoxStyle` is normally based on `DefaultTextBoxStyle`, so define that as well. The smoke
  app's `App.xaml` has minimal definitions of all three.
- **Unpackaged self-contained apps** need the Windows App SDK runtime bundled (`WindowsAppSDKSelfContained=true`, as the smoke
  app sets it). Without it the app fails at start with `REGDB_E_CLASSNOTREG`, trimmed or not.
- **Third-party controls** (for example Syncfusion) can produce trim warnings in their own assemblies. They are not from this
  library, but a trimmed app that uses them must be run to confirm it still works.
- **Do not switch between trimmed and untrimmed publishes in the same `obj` folder.** The second publish reuses stale
  intermediate output and produces a broken build. Clean `obj` (or publish into a separate build tree) between the two.

What the smoke scenarios exercise (23 in the 2026-12-04 run; the final Native AOT run has 30 scenarios, and the areas below are the ones the 23 covered): the DI bootstrap and service resolution (navigation and dialog services are resolved, not
run), view and window resolution by name, enum helpers, localisation, the splash screen ViewModel, the single and multiple
selection views (loaded and bound), the dynamic theme dictionary and JSON preferences. They do not open every page or dialog
of an application, and they do not exercise every control.

## Native AOT Support

Native AOT is verified for one configuration: `net11.0-windows10.0.26100.0`, `win-x64`, unpackaged, self-contained,
`PublishAot=true`. The smoke app's 35 scenarios pass as a native binary (exit 0, 100 of 100 launches, 2026-12-05). The head is **not** marked
`IsAotCompatible`, and the library makes no blanket Native AOT claim: the framework still carries trim and AOT
suppressions (see `docs/AOT-READINESS-REVIEW.md`). x86, arm64, net10.0 and non-Windows targets are not verified.

The trimming requirements above apply to a Native AOT app too, and the following is required in addition:

- **Consumer types bound to WinUI controls must be `partial`, and the project must set `AllowUnsafeBlocks`.** The single
  and multiple selection views bind through the internal adapters `SelectionCommand` and `SelectionItemList`, which the
  XAML compiler can bind under AOT. An application that binds its own `ICommand` or `ObservableCollection<T>` to a WinUI
  control (for example `Button.Command` or `ListView.ItemsSource`) must make those classes `partial` and set
  `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`. Without `AllowUnsafeBlocks`, the `ItemsSource` setter fails with `E_INVALIDARG`.

**Breaking change:** the selection views' XAML bindings changed (no public API signature did). An application that derives
from or copies `SingleSelectionView` or `MultipleSelectionView` must update its own XAML bindings to match.

## Platform Requirements

- **Target Framework**: net10.0-windows10.0.26100.0
- **Minimum Version**: Windows 10.0.26100.0 (Version 2004)
- **Recommended**: Windows 11 for best experience
- **Architecture**: x86, x64, ARM64

## Documentation

- [Framework Documentation](https://github.com/I-Synergy/I-Synergy.Framework)
- [WinUI 3 Documentation](https://docs.microsoft.com/windows/apps/winui/)
- [Windows App SDK](https://docs.microsoft.com/windows/apps/windows-app-sdk/)
- [Sample Applications](https://github.com/I-Synergy/I-Synergy.Framework/tree/main/samples)

## Related Packages

- **I-Synergy.Framework.UI** - Base UI abstractions
- **I-Synergy.Framework.Core** - Core framework
- **I-Synergy.Framework.Mvvm** - MVVM framework
- **I-Synergy.Framework.UI.WPF** - WPF implementation
- **I-Synergy.Framework.UI.Maui** - MAUI implementation

## Support

For issues, questions, or contributions, please visit the [GitHub repository](https://github.com/I-Synergy/I-Synergy.Framework).
