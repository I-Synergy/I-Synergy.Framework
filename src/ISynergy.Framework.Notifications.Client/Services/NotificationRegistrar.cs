using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Models;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Client.Serialization;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace ISynergy.Framework.Notifications.Client.Services;

/// <summary>
/// Tells the server where this installation is reached while the application is closed. It runs beside the pop-ups, because
/// it can wait for the answer of the user to the question of the system.
/// </summary>
internal sealed class NotificationRegistrar(
    NotificationClientOptions options,
    INotificationApi api,
    INotificationStore store,
    IEnumerable<ISystemNotifications> systems,
    NotificationAccess access,
    TimeProvider clock,
    ILogger<NotificationRegistrar> logger)
{
    /// <summary>The name of the stored text.</summary>
    internal const string StoreKey = "device";

    /// <summary>The server forgets an installation that it has not heard of for a long time.</summary>
    internal static readonly TimeSpan RenewalInterval = TimeSpan.FromDays(1);

    /// <summary>How long after a failure is tried again.</summary>
    internal static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(15);

    private readonly Channel<bool> _requests = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly ISystemNotifications? _system = systems.FirstOrDefault(system => system.Service != NotificationPushServices.None);

    private NotificationPushSettings? _settings;
    private DateTimeOffset _settingsExpireAt;

    /// <summary>Looks again whether something changed, for example the account.</summary>
    public void Request() => _requests.Writer.TryWrite(true);

    /// <summary>Keeps the registration right until the application closes.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (_system is null || !options.SystemNotifications)
            return;

        try
        {
            while (true)
            {
                var wait = RenewalInterval;

                try
                {
                    await RegisterAsync(_system, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    // No network, or a device without the push service. The pop-ups in the application do not depend on it.
                    logger.LogDebug(exception, "This device could not be registered for notifications while the application is closed; trying again later");
                    wait = RetryInterval;
                }

                await WaitAsync(wait, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The application closes.
        }
    }

    /// <summary>Removes the notification of the system, now that the application shows it.</summary>
    public async Task RemoveAsync(Guid notificationId, CancellationToken cancellationToken)
    {
        if (_system is null || !options.SystemNotifications)
            return;

        try
        {
            await _system.RemoveAsync(notificationId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug(exception, "The notification of the system could not be removed");
        }
    }

    private async Task RegisterAsync(ISystemNotifications system, CancellationToken cancellationToken)
    {
        var settings = await GetSettingsAsync(cancellationToken).ConfigureAwait(false);

        if (!settings.Services.Contains(system.Service)
            || await system.GetAddressAsync(settings, cancellationToken).ConfigureAwait(false) is not { } address)
            return;

        // Asked after the address, because the user can take a while to answer the question of the system.
        var accessToken = await access.GetTokenAsync(cancellationToken).ConfigureAwait(false);
        var language = (CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName;
        var fingerprint = CreateFingerprint(
            options.Server, options.Application, AccessTokenAccount.Read(accessToken), address.Value, address.PublicKey, address.Secret, options.Version, language);

        var state = await ReadAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();

        if (state.Fingerprint == fingerprint && now - state.RegisteredAt < RenewalInterval)
            return;

        // A backup that is put back on another device brings the identifier along, while the first device is still used. Windows
        // gives out a new address often and has no such backup.
        var addressHash = CreateFingerprint(address.Value);
        if (system.Service != NotificationPushServices.Windows && state.AddressHash is not null && state.AddressHash != addressHash)
            state = new NotificationRegistrationState(Guid.NewGuid());

        // Stored first, so that a registration of which the answer was lost is replaced and not doubled.
        if (state.Fingerprint is null)
            await WriteAsync(state, cancellationToken).ConfigureAwait(false);

        await api.RegisterAsync(
            new NotificationDeviceRegistration
            {
                DeviceId = state.DeviceId,
                Address = address,
                Platform = options.Platform,
                Version = options.Version,
                Language = language.Length == 2 ? language : NotificationMessage.FallbackLanguage
            },
            accessToken,
            cancellationToken).ConfigureAwait(false);

        await WriteAsync(state with { AddressHash = addressHash, Fingerprint = fingerprint, RegisteredAt = now }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<NotificationPushSettings> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        if (_settings is null || now >= _settingsExpireAt)
        {
            _settings = await api.GetPushSettingsAsync(cancellationToken).ConfigureAwait(false);
            _settingsExpireAt = now + RenewalInterval;
        }

        return _settings;
    }

    private async Task<NotificationRegistrationState> ReadAsync(CancellationToken cancellationToken)
    {
        var json = await store.ReadAsync(StoreKey, cancellationToken).ConfigureAwait(false);

        try
        {
            if (!string.IsNullOrEmpty(json)
                && JsonSerializer.Deserialize(json, NotificationStateJsonContext.Default.NotificationRegistrationState) is { } state
                && state.DeviceId != Guid.Empty)
                return state;
        }
        catch (JsonException)
        {
            // A damaged text counts as nothing stored.
        }

        return new NotificationRegistrationState(Guid.NewGuid());
    }

    private ValueTask WriteAsync(NotificationRegistrationState state, CancellationToken cancellationToken) =>
        store.WriteAsync(StoreKey, JsonSerializer.Serialize(state, NotificationStateJsonContext.Default.NotificationRegistrationState), cancellationToken);

    private static string CreateFingerprint(params string?[] values) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', values))));

    private async Task WaitAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(duration, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);

        try
        {
            await _requests.Reader.ReadAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The moment has come.
        }
    }
}
