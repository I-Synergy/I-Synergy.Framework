using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.Notifications.Client.Tests.Fixtures;

internal sealed class FakeApi : INotificationApi
{
    private readonly Lock _lock = new();
    private readonly List<(Guid Id, string? AccessToken)> _confirmations = [];
    private readonly List<(NotificationDeviceRegistration Registration, string? AccessToken)> _registrations = [];

    public List<NotificationMessage> Public { get; } = [];

    public Dictionary<string, PersonalNotificationList> Personal { get; } = [];

    public bool IsOffline { get; set; }

    public bool RefusesPersonal { get; set; }

    public int Fetches { get; private set; }

    public IReadOnlyList<(Guid Id, string? AccessToken)> Confirmations
    {
        get
        {
            lock (_lock)
                return [.. _confirmations];
        }
    }

    public Task<NotificationList> GetPublicAsync(CancellationToken cancellationToken)
    {
        ThrowWhenOffline();
        Fetches++;
        return Task.FromResult(new NotificationList([.. Public]));
    }

    public Task<PersonalNotificationList> GetPersonalAsync(string accessToken, CancellationToken cancellationToken)
    {
        ThrowWhenOffline();

        if (RefusesPersonal)
            throw new HttpRequestException("401");

        return Task.FromResult(Personal.GetValueOrDefault(accessToken, new PersonalNotificationList([], [])));
    }

    public Task ConfirmAsync(Guid notificationId, string? accessToken, CancellationToken cancellationToken)
    {
        ThrowWhenOffline();

        lock (_lock)
            _confirmations.Add((notificationId, accessToken));

        return Task.CompletedTask;
    }

    public NotificationPushServices[] PushServices { get; set; } = [NotificationPushServices.Google];

    public IReadOnlyList<(NotificationDeviceRegistration Registration, string? AccessToken)> Registrations
    {
        get
        {
            lock (_lock)
                return [.. _registrations];
        }
    }

    public Task<NotificationPushSettings> GetPushSettingsAsync(CancellationToken cancellationToken)
    {
        ThrowWhenOffline();
        return Task.FromResult(new NotificationPushSettings(PushServices, null));
    }

    public Task RegisterAsync(NotificationDeviceRegistration registration, string? accessToken, CancellationToken cancellationToken)
    {
        ThrowWhenOffline();

        lock (_lock)
            _registrations.Add((registration, accessToken));

        return Task.CompletedTask;
    }

    private void ThrowWhenOffline()
    {
        if (IsOffline)
            throw new HttpRequestException("offline");
    }
}
