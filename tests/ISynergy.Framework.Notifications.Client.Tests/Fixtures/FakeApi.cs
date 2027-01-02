using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.Notifications.Client.Tests.Fixtures;

internal sealed class FakeApi : INotificationApi
{
    private readonly Lock _lock = new();
    private readonly List<(Guid Id, string? AccessToken)> _confirmations = [];

    public List<NotificationMessage> Public { get; } = [];

    public Dictionary<string, PersonalNotificationList> Personal { get; } = [];

    public bool IsOffline { get; set; }

    public bool RefusesPersonal { get; set; }

    public int Fetches { get; private set; }

    public string? LastVersion { get; private set; }

    public IReadOnlyList<(Guid Id, string? AccessToken)> Confirmations
    {
        get
        {
            lock (_lock)
                return [.. _confirmations];
        }
    }

    public Task<NotificationList> GetPublicAsync(string? version, CancellationToken cancellationToken)
    {
        ThrowWhenOffline();
        LastVersion = version;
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

    private void ThrowWhenOffline()
    {
        if (IsOffline)
            throw new HttpRequestException("offline");
    }
}
