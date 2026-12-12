using ISynergy.Framework.Core.Messages;
using ISynergy.Framework.Globalization.Extensions;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Messages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using Sample.Diagnostics;
using Sample.ViewModels;
using System.Globalization;

namespace Sample;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public sealed partial class App : Application
{
    /// <summary>
    /// Initializes the singleton application object.  This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
        : base()
    {
        try
        {
            InitializeComponent();

            // Subscribe to authentication messages after component initialization
            _commonServices?.MessengerService.Register<UserSignedInMessage>(this, OnUserSignedIn, keepTargetAlive: true);
            _commonServices?.MessengerService.Register<UserSignedOutMessage>(this, OnUserSignedOut, keepTargetAlive: true);
        }
        catch (Exception ex)
        {
            _logger?.LogCritical(ex, "Error in App constructor");
        }
    }

    protected override async Task InitializeApplicationAsync()
    {
        try
        {
            _logger?.LogTrace("Starting application initialization");

            if (_commonServices?.BusyService != null)
            {
                _commonServices.BusyService.UpdateMessage("Start doing important stuff");
                await Task.Delay(2000);
                _commonServices.BusyService.UpdateMessage("Done doing important stuff");
                await Task.Delay(2000);
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error in first part of InitializeApplicationAsync");

            if (_dialogService != null)
            {
                try
                {
                    await _dialogService.ShowErrorAsync("Failed doing important stuff", "Fake error message");
                }
                catch (Exception dialogEx)
                {
                    _logger?.LogError(dialogEx, "Error showing dialog");
                }
            }
        }

        try
        {
            if (_commonServices?.BusyService != null)
            {
                _commonServices.BusyService.UpdateMessage("Applying migrations");
                await Task.Delay(2000);
                _commonServices.BusyService.UpdateMessage("Done applying migrations");
                await Task.Delay(2000);
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error in second part of InitializeApplicationAsync");

            if (_dialogService != null)
            {
                try
                {
                    await _dialogService.ShowErrorAsync("Failed to apply migrations", "Fake error message");
                }
                catch (Exception dialogEx)
                {
                    _logger?.LogError(dialogEx, "Error showing dialog");
                }
            }
        }

        // Signal to the framework that initialization is complete.
        // This will trigger ApplicationLoaded event if UI is also ready.
        _logger?.LogTrace("Application initialization complete, signaling framework");
        StartupDiagnostics.Milestone("application initialized");
        _lifecycleService?.SignalApplicationInitialized();
    }

    protected override async void OnApplicationLoaded(object? sender, EventArgs e)
    {
        base.OnApplicationLoaded(sender, e);
        StartupDiagnostics.Milestone("application loaded");

        try
        {
            _commonServices.BusyService.StartBusy();

            // Wait for the loading view to complete if it's a video (for Image and None types, this returns immediately)
            await WaitForLoadingViewAsync();

            _logger.LogInformation("Application loaded event: checking for auto-login");

            // The demo sample goes straight to the shell; authentication accepts any user.
            _logger.LogInformation("Authenticating demo user");
            var authenticationService = Services.GetRequiredService<Sample.Abstractions.Services.IAuthenticationService>();
            await authenticationService.AuthenticateWithUsernamePasswordAsync("admin", "Welkom01");
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error in ApplicationLoaded");
        }
        finally
        {
            _commonServices.BusyService.StopBusy();
        }
    }

    /// <summary>
    /// Customizes the <see cref="NumberFormatInfo"/> after the culture is applied.
    /// </summary>
    protected override void ConfigureNumberFormat(CultureInfo culture)
    {
        base.ConfigureNumberFormat(culture);

        if (_settingsService?.GlobalSettings is not null)
        {
            culture.NumberFormat.CurrencySymbol = "€";
            culture.NumberFormat.CurrencyDecimalDigits = _settingsService.GlobalSettings.Decimals;
            culture.NumberFormat.NumberDecimalDigits = _settingsService.GlobalSettings.Decimals;
            culture.NumberFormat.CurrencyNegativePattern = 1;
            culture.NumberFormat.NumberNegativePattern = 1;
            culture.NumberFormat.PercentNegativePattern = 1;
        }
    }

    /// <summary>
    /// Called when a user signs in.
    /// </summary>
    private async void OnUserSignedIn(UserSignedInMessage message)
    {
        try
        {
            _logger?.LogTrace("Authentication succeeded event received");

            // Re-apply the culture so ConfigureNumberFormat picks up the
            // latest GlobalSettings. The framework handles both
            // DefaultThreadCurrentCulture and UI-thread CurrentCulture.
            var culture = CultureInfo.DefaultThreadCurrentCulture ?? CultureInfo.CurrentCulture;
            culture.ApplyCulture(_commonServices?.MessengerService, ConfigureNumberFormat);

            _logger?.LogTrace("Navigate to Shell");
            if (_navigationService != null)
            {
                await _navigationService.NavigateModalAsync<IShellViewModel>();
                StartupDiagnostics.Milestone("shell presented");
                await StartupDiagnostics.NavigateEachPageAsync(_navigationService, Services);
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error in OnUserSignedIn");
            StartupDiagnostics.Milestone($"sign-in handling failed: {ex}");

            if (_dialogService != null)
            {
                try
                {
                    await _dialogService.ShowErrorAsync("Error occurred during authentication success handling. The application may need to be restarted.");
                }
                catch
                {
                    // Can't show dialog
                }
            }
        }
    }

    /// <summary>
    /// Called when a user signs out.
    /// </summary>
    private async void OnUserSignedOut(UserSignedOutMessage message)
    {
        try
        {
            _logger?.LogTrace("Authentication failed event received");
            Baggage.ClearBaggage();

            _logger?.LogTrace("Navigate to SignIn page");
            if (_navigationService != null)
            {
                await _navigationService.NavigateModalAsync<AuthenticationViewModel>();
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error in OnUserSignedOut");

            if (_dialogService != null)
            {
                try
                {
                    await _dialogService.ShowErrorAsync("Error occurred during authentication failure handling. The application may need to be restarted.");
                }
                catch
                {
                    // Can't show dialog
                }
            }
        }
    }

    protected override async Task HandleApplicationInitializedAsync()
    {
        try
        {
            _commonServices?.BusyService.StartBusy();

            if (_navigationService != null)
            {
                _logger?.LogTrace("Navigate to SignIn page");
                try
                {
                    await _navigationService.NavigateModalAsync<AuthenticationViewModel>();
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Error navigating to authentication");

                    // Show error dialog as last resort
                    if (_dialogService != null)
                    {
                        await _dialogService.ShowErrorAsync("Failed to navigate to login screen. The application may need to be restarted.");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error in HandleApplicationInitializedAsync");

            // Show error dialog if possible
            if (_dialogService != null)
            {
                try
                {
                    await _dialogService.ShowErrorAsync("Application initialization failed. Please restart the application.");
                }
                catch
                {
                    // Last resort - can't even show an error dialog
                }
            }
        }
        finally
        {
            _commonServices?.BusyService.StopBusy();
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            // Unregister message handlers
            _commonServices.MessengerService.Unregister<ShowInformationMessage>(this);
            _commonServices.MessengerService.Unregister<ShowWarningMessage>(this);
            _commonServices.MessengerService.Unregister<ShowErrorMessage>(this);
            _commonServices.MessengerService.Unregister<UserSignedInMessage>(this);
            _commonServices.MessengerService.Unregister<UserSignedOutMessage>(this);
        }
    }
}

