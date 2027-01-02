using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Text.Json;
using System.Threading.Channels;

namespace ISynergy.Framework.Notifications.Client.Services;

/// <summary>
/// Receives the notifications and shows them one after another. Everything happens in one loop, so nothing is shown twice
/// and nothing needs a lock; the public methods only leave a request for that loop.
/// </summary>
internal sealed class NotificationService(
    NotificationClientOptions options,
    INotificationApi api,
    INotificationConnection connection,
    INotificationStore store,
    INotificationPresenter presenter,
    IServiceProvider services,
    TimeProvider clock,
    ILogger<NotificationService> logger) : INotificationService, IAsyncDisposable, IDisposable
{
    /// <summary>How often is checked whether somebody signed in or out.</summary>
    internal static readonly TimeSpan AccountCheckInterval = TimeSpan.FromMinutes(1);

    /// <summary>How long after a failed request the lists are fetched again.</summary>
    internal static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(1);

    private readonly Channel<Request> _requests = Channel.CreateUnbounded<Request>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _stopping = new();
    private readonly NotificationDeviceStates _states = new(store);

    private List<NotificationMessage> _messages = [];
    private PersonalNotificationList _personal = new([], []);
    private DateTimeOffset _nextFetch;
    private DateTimeOffset _nextAccountCheck;
    private string? _account;
    private CancellationTokenSource? _connectionStopping;
    private Task _connection = Task.CompletedTask;
    private Task _loop = Task.CompletedTask;
    private int _started;
    private int _disposed;

    private enum RequestKinds
    {
        Refresh,
        Reopened
    }

    /// <inheritdoc />
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
            return;

        if (!options.IsConfigured)
        {
            logger.LogInformation("No notification server is configured; notifications are off");
            return;
        }

        _loop = RunAsync(_stopping.Token);
    }

    /// <inheritdoc />
    public void Reopened() => _requests.Writer.TryWrite(new Request(RequestKinds.Reopened, null));

    /// <inheritdoc />
    public void Refresh() => _requests.Writer.TryWrite(new Request(RequestKinds.Refresh, null));

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;

        await _stopping.CancelAsync().ConfigureAwait(false);
        await _loop.ConfigureAwait(false);
        _stopping.Dispose();
    }

    /// <summary>
    /// Stops without waiting: the container of an application that closes disposes synchronously on the UI thread, which
    /// the loop may need.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;

        _stopping.Cancel();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        // The caller is the start of the application; give it back its thread first.
        await Task.Yield();

        try
        {
            await _states.WakeAsync(cancellationToken).ConfigureAwait(false);
            string? version = null;

            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await UpdateAsync(version, cancellationToken).ConfigureAwait(false);
                    await ShowDueAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    // A notification never stops the application it is shown in.
                    logger.LogWarning(exception, "Showing the notifications failed; trying again later");
                    _nextFetch = clock.GetUtcNow() + RetryInterval;
                }

                version = await WaitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The application closes.
        }
        finally
        {
            await StopConnectionAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Fetches the lists when it is time, and follows signing in and out.</summary>
    private async Task UpdateAsync(string? version, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        if (now < _nextFetch && now < _nextAccountCheck)
            return;

        var accessToken = await GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);
        var account = AccessTokenAccount.Read(accessToken);
        _nextAccountCheck = now + AccountCheckInterval;

        var accountChanged = account != _account;
        _account = account;

        // What the previous account received is not for the next one.
        if (accountChanged)
            _personal = new PersonalNotificationList([], []);

        if (accountChanged || _connectionStopping is null)
            await RestartConnectionAsync(cancellationToken).ConfigureAwait(false);

        if (!accountChanged && now < _nextFetch)
            return;

        try
        {
            await FetchAsync(version, accessToken, cancellationToken).ConfigureAwait(false);
            _nextFetch = now + options.RefreshInterval;
        }
        catch (Exception exception) when (IsRequestFailure(exception, cancellationToken))
        {
            // No network, or the server is away. What was fetched before stays.
            logger.LogDebug(exception, "The notifications could not be fetched; trying again later");
            _nextFetch = now + (RetryInterval < options.RefreshInterval ? RetryInterval : options.RefreshInterval);
        }
    }

    private async Task FetchAsync(string? version, string? accessToken, CancellationToken cancellationToken)
    {
        await _states.LoadAsync(cancellationToken).ConfigureAwait(false);

        foreach (var notificationId in _states.Unreported)
            await TryReportAsync(notificationId, accessToken, cancellationToken).ConfigureAwait(false);

        var list = await api.GetPublicAsync(version, cancellationToken).ConfigureAwait(false);

        if (accessToken is null)
            _personal = new PersonalNotificationList([], []);
        else
            await TryFetchPersonalAsync(accessToken, cancellationToken).ConfigureAwait(false);

        _messages = [.. list.Messages.Concat(_personal.Messages).Where(message => message.Texts.Count > 0).OrderBy(message => message.StartsAt)];

        await _states.ForgetAllExceptAsync(_messages.Select(message => message.Id).ToHashSet(), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Fetches the list of the user. When that fails, for example on a refused token, the other notifications still show.</summary>
    private async Task TryFetchPersonalAsync(string accessToken, CancellationToken cancellationToken)
    {
        try
        {
            _personal = await api.GetPersonalAsync(accessToken, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRequestFailure(exception, cancellationToken))
        {
            logger.LogDebug(exception, "The notifications of the user could not be fetched; trying again later");
        }
    }

    private static bool IsRequestFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or JsonException
        || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    private async Task ShowDueAsync(CancellationToken cancellationToken)
    {
        foreach (var message in _messages)
        {
            await _states.LoadAsync(cancellationToken).ConfigureAwait(false);

            if (!IsDue(message, clock.GetUtcNow()) || CreatePrompt(message) is not { } prompt)
                continue;

            var result = await presenter.ShowAsync(prompt, cancellationToken).ConfigureAwait(false);
            await AnswerAsync(message, result, cancellationToken).ConfigureAwait(false);
        }
    }

    private bool IsDue(NotificationMessage message, DateTimeOffset now) =>
        message.AppliesTo(options.Platform, options.Version, now)
        && !_personal.Confirmed.Contains(message.Id)
        && _states[message.Id] is { Confirmed: false } state
        && (state.SnoozedUntil is null || state.SnoozedUntil <= now);

    private async Task AnswerAsync(NotificationMessage message, NotificationResults result, CancellationToken cancellationToken)
    {
        // An update that was opened in the store is not installed yet. The notification returns until it is.
        if (result == NotificationResults.ActionOpened)
        {
            result = message is { Action: NotificationActions.Update, OlderThanVersion: not null }
                ? NotificationResults.SnoozedForAnHour
                : NotificationResults.Confirmed;
        }

        switch (result)
        {
            case NotificationResults.Confirmed:
                await _states.SetAsync(message.Id, new NotificationDeviceState(true, false, null), cancellationToken).ConfigureAwait(false);
                await TryReportAsync(message.Id, await GetAccessTokenAsync(cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
                break;

            case NotificationResults.SnoozedForAnHour:
                await SnoozeAsync(message.Id, TimeSpan.FromHours(1), cancellationToken).ConfigureAwait(false);
                break;

            case NotificationResults.SnoozedForADay:
                await SnoozeAsync(message.Id, TimeSpan.FromDays(1), cancellationToken).ConfigureAwait(false);
                break;
        }
    }

    private Task SnoozeAsync(Guid notificationId, TimeSpan duration, CancellationToken cancellationToken) =>
        _states.SetAsync(notificationId, new NotificationDeviceState(false, false, clock.GetUtcNow() + duration), cancellationToken);

    private async Task TryReportAsync(Guid notificationId, string? accessToken, CancellationToken cancellationToken)
    {
        try
        {
            await api.ConfirmAsync(notificationId, accessToken, cancellationToken).ConfigureAwait(false);
            await _states.SetAsync(notificationId, new NotificationDeviceState(true, true, null), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRequestFailure(exception, cancellationToken))
        {
            // The device remembers it; the next time the lists are fetched it is reported first.
            logger.LogDebug(exception, "The confirmation could not be sent; trying again later");
        }
    }

    private NotificationPrompt? CreatePrompt(NotificationMessage message)
    {
        var culture = CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture;

        if (message.GetText(culture, out var language) is not { } text)
            return null;

        var (action, url) = GetAction(message);

        return new NotificationPrompt
        {
            Id = message.Id,
            Title = text.Title,
            Body = text.Body,
            Language = language,
            IsRightToLeft = IsRightToLeft(language),
            Action = action,
            ActionUrl = url,
            Labels = NotificationLabels.For(culture)
        };
    }

    /// <summary>Leaves the extra button out when there is nothing safe to open.</summary>
    private (NotificationActions Action, Uri? Url) GetAction(NotificationMessage message)
    {
        switch (message.Action)
        {
            case NotificationActions.Update when Uri.TryCreate(options.StoreUrl, UriKind.Absolute, out var store):
                return (NotificationActions.Update, store);

            case NotificationActions.Update when options.Platform == NotificationPlatforms.Web:
                return (NotificationActions.Update, null);

            case NotificationActions.Link when Uri.TryCreate(message.ActionUrl, UriKind.Absolute, out var link) && link.Scheme == Uri.UriSchemeHttps:
                return (NotificationActions.Link, link);

            default:
                return (NotificationActions.None, null);
        }
    }

    private static bool IsRightToLeft(string language)
    {
        try
        {
            return CultureInfo.GetCultureInfo(language).TextInfo.IsRightToLeft;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    private async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (options.AccessTokenProvider is null)
            return null;

        try
        {
            var accessToken = await options.AccessTokenProvider(services, cancellationToken).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(accessToken) ? null : accessToken;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // The code of the application failed. Notifications that need no sign-in still arrive.
            logger.LogWarning(exception, "The access token for the notifications could not be obtained");
            return null;
        }
    }

    private async Task RestartConnectionAsync(CancellationToken cancellationToken)
    {
        await StopConnectionAsync().ConfigureAwait(false);

        _connectionStopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _connection = KeepConnectedAsync(_connectionStopping.Token);
    }

    private async Task KeepConnectedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await connection.RunAsync(
                () => GetAccessTokenAsync(cancellationToken),
                version => _requests.Writer.TryWrite(new Request(RequestKinds.Refresh, version)),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopped on purpose.
        }
    }

    private async Task StopConnectionAsync()
    {
        if (_connectionStopping is null)
            return;

        await _connectionStopping.CancelAsync().ConfigureAwait(false);
        await _connection.ConfigureAwait(false);
        _connectionStopping.Dispose();
        _connectionStopping = null;
    }

    /// <summary>Waits for a request or for the next moment something has to happen.</summary>
    /// <returns>The version of the signal that ended the wait, if it was one.</returns>
    private async Task<string?> WaitAsync(CancellationToken cancellationToken)
    {
        var wait = GetNextMoment() - clock.GetUtcNow();

        if (wait > TimeSpan.Zero)
        {
            using var timeout = new CancellationTokenSource(wait, clock);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);

            try
            {
                await _requests.Reader.WaitToReadAsync(linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // The moment has come.
            }
        }

        string? version = null;
        var signalled = false;

        while (_requests.Reader.TryRead(out var request))
        {
            _nextFetch = default;
            version = request.Version ?? version;
            signalled |= request.Version is not null;

            if (request.Kind == RequestKinds.Reopened)
                await _states.WakeAsync(cancellationToken).ConfigureAwait(false);
        }

        // Everyone gets the signal at the same moment; spread the requests that follow.
        if (signalled)
            await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(0, 2000)), clock, cancellationToken).ConfigureAwait(false);

        return version;
    }

    private DateTimeOffset GetNextMoment()
    {
        var now = clock.GetUtcNow();
        var next = _nextFetch;

        if (options.AccessTokenProvider is not null && _nextAccountCheck < next)
            next = _nextAccountCheck;

        foreach (var message in _messages)
        {
            if (message.StartsAt > now && message.StartsAt < next)
                next = message.StartsAt;

            if (_states[message.Id] is { Confirmed: false, SnoozedUntil: { } until } && until > now && until < next)
                next = until;
        }

        // A pop-up that disappeared without an answer is due right away; leave the application a moment.
        var soonest = now + TimeSpan.FromSeconds(2);
        return _messages.Any(message => IsDue(message, now)) && soonest < next ? soonest : next;
    }

    private readonly record struct Request(RequestKinds Kind, string? Version);
}
