using ISynergy.Framework.AspNetCore.Notifications.Models;
using ISynergy.Framework.AspNetCore.Notifications.Services;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using System.Globalization;
using System.Security.Claims;

namespace ISynergy.Framework.AspNetCore.Notifications.Components;

/// <summary>
/// The page to write, send, follow and withdraw notifications.
/// </summary>
public sealed partial class NotificationConsole
{
    private readonly CancellationTokenSource _closing = new();

    private IReadOnlyList<NotificationApplication> _applications = [];
    private IReadOnlyList<NotificationOverview>? _notifications;
    private IReadOnlyList<NotificationConfirmation> _confirmations = [];
    private TimeZoneInfo _timeZone = TimeZoneInfo.Utc;
    private NotificationOverview? _withdrawing;
    private Guid? _opened;
    private string? _error;
    private string? _success;
    private bool _editing;
    private bool _busy;

    [CascadingParameter]
    private Task<AuthenticationState>? AuthenticationState { get; set; }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _closing.CancelAsync();
        _closing.Dispose();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        // The server does not know the time zone of the administrator; the browser does.
        _timeZone = await GetTimeZoneAsync();
        await RunAsync(LoadAsync);
        StateHasChanged();
    }

    private async Task LoadAsync()
    {
        _applications = await Manager.GetApplicationsAsync(_closing.Token);
        _notifications = await Manager.GetNotificationsAsync(cancellationToken: _closing.Token);
    }

    private void OpenEditor()
    {
        _error = _success = null;
        _withdrawing = null;
        _editing = true;
    }

    private void CloseEditor() => _editing = false;

    private Task SendAsync(NotificationDraft draft) => RunAsync(async () =>
    {
        var result = await Manager.SendAsync(draft, await GetAdministratorAsync(), _closing.Token);

        if (result.Errors.Count > 0)
        {
            _error = string.Join(' ', result.Errors.Select(error => ConsoleTexts.Get($"Error_{error}")));
            return;
        }

        _editing = false;
        _success = ConsoleTexts.Get("Sent");
        await LoadAsync();
    });

    private Task WithdrawAsync() => RunAsync(async () =>
    {
        if (_withdrawing is null)
            return;

        await Manager.WithdrawAsync(_withdrawing.Message.Id, await GetAdministratorAsync(), _closing.Token);

        _withdrawing = null;
        _success = ConsoleTexts.Get("Withdrawn");
        await LoadAsync();
    });

    private Task ToggleDetailsAsync(NotificationOverview notification) => RunAsync(async () =>
    {
        if (_opened == notification.Message.Id)
        {
            _opened = null;
            return;
        }

        _confirmations = await Manager.GetConfirmationsAsync(notification.Message.Id, cancellationToken: _closing.Token);
        _opened = notification.Message.Id;
    });

    /// <summary>
    /// Runs one action after checking the rights of the administrator again: the page can stay open long after somebody
    /// lost them.
    /// </summary>
    private async Task RunAsync(Func<Task> action)
    {
        if (_busy)
            return;

        _busy = true;
        _error = _success = null;

        try
        {
            if (AuthenticationState is null
                || !(await Authorization.AuthorizeAsync((await AuthenticationState).User, Options.AdministratorPolicy)).Succeeded)
            {
                _error = ConsoleTexts.Get("NotAuthorized");
                return;
            }

            await action();
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
            // The administrator left the page.
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "An action on the notifications page failed");
            _error = ConsoleTexts.Get("Failed");
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task<NotificationAdministrator> GetAdministratorAsync()
    {
        var user = (await AuthenticationState!).User;
        var id = user.FindFirstValue(Options.UserIdClaimType) ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

        return new NotificationAdministrator(Guid.TryParse(id, out var userId) ? userId : null, user.Identity?.Name);
    }

    private async Task<TimeZoneInfo> GetTimeZoneAsync()
    {
        try
        {
            await using var module = await Script.InvokeAsync<IJSObjectReference>(
                "import", _closing.Token, "./_content/I-Synergy.Framework.AspNetCore.Notifications/console.js");

            return TimeZoneInfo.FindSystemTimeZoneById(await module.InvokeAsync<string>("getTimeZone", _closing.Token));
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or TimeZoneNotFoundException or InvalidTimeZoneException or OperationCanceledException)
        {
            // The page says which time zone it uses, so universal time is clear as well.
            Logger.LogDebug(exception, "The time zone of the browser is not available");
            return TimeZoneInfo.Utc;
        }
    }

    private static string GetTitle(NotificationOverview notification) =>
        notification.Message.GetText(CultureInfo.CurrentUICulture, out _)?.Title ?? string.Empty;

    private string GetAudience(NotificationOverview notification)
    {
        var application = _applications.FirstOrDefault(row => row.Code == notification.Application)?.Name ?? notification.Application;

        return notification.Message.Audience switch
        {
            NotificationAudiences.Application => application ?? string.Empty,
            NotificationAudiences.User when application is not null => $"{ConsoleTexts.Get("OneUser")} ({application})",
            NotificationAudiences.User => ConsoleTexts.Get("OneUser"),
            _ => ConsoleTexts.Get("Everyone")
        };
    }

    private static string GetCounts(NotificationOverview notification) =>
        notification.Message.Audience == NotificationAudiences.User
            ? notification.ConfirmedByName.ToString(CultureInfo.CurrentCulture)
            : ConsoleTexts.Format("ConfirmedCounts", notification.ConfirmedByName, notification.ConfirmedAnonymously);

    private string GetPeriod(NotificationMessage message) =>
        message.EndsAt is { } end ? $"{Show(message.StartsAt)} – {Show(end)}" : Show(message.StartsAt);

    private string Show(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, _timeZone).ToString("g", CultureInfo.CurrentCulture);
}
