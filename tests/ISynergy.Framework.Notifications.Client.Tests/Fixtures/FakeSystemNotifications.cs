using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using System.Collections.Concurrent;

namespace ISynergy.Framework.Notifications.Client.Tests.Fixtures;

internal sealed class FakeSystemNotifications : ISystemNotifications
{
    public NotificationPushServices Service => NotificationPushServices.Google;

    public string? Address { get; set; } = "address-1";

    public bool Fails { get; set; }

    public int Asked { get; private set; }

    public ConcurrentQueue<Guid> Removed { get; } = new();

    public Task<NotificationAddress?> GetAddressAsync(NotificationPushSettings settings, CancellationToken cancellationToken = default)
    {
        Asked++;

        if (Fails)
            throw new InvalidOperationException("No push service on this device.");

        return Task.FromResult(Address is null ? null : new NotificationAddress(Service, Address));
    }

    public Task RemoveAsync(Guid notificationId, CancellationToken cancellationToken = default)
    {
        Removed.Enqueue(notificationId);
        return Task.CompletedTask;
    }
}
