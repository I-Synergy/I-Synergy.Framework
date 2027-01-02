using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.Notifications.Blazor.Services;

/// <summary>
/// The notifications of the browser, through the service worker of this package.
/// </summary>
internal sealed class BrowserSystemNotifications(NotificationScript script) : ISystemNotifications
{
    /// <summary>The states that the script returns.</summary>
    private const string Granted = "granted";
    private const string CanBeAsked = "default";

    /// <summary>Called when <see cref="CanAsk"/> changed.</summary>
    public event Action? Changed;

    /// <summary>Gets a value indicating whether the browser can ask the user for permission.</summary>
    public bool CanAsk { get; private set; }

    /// <inheritdoc />
    public NotificationPushServices Service => NotificationPushServices.Web;

    /// <summary>Asks the user for permission. The address follows with the next <see cref="GetAddressAsync"/>.</summary>
    public async Task AskAsync()
    {
        var state = await script.InvokeAsync<string>("askPermission", CancellationToken.None);
        SetCanAsk(state == CanBeAsked);
    }

    /// <inheritdoc />
    public async Task<NotificationAddress?> GetAddressAsync(NotificationPushSettings settings, CancellationToken cancellationToken = default)
    {
        if (settings.WebPublicKey is not { } serverKey)
            return null;

        var state = await script.InvokeAsync<string>("getPermission", cancellationToken);
        SetCanAsk(state == CanBeAsked);

        if (state != Granted)
            return null;

        // The address, the public key and the secret; texts need no reflection to read.
        return await script.InvokeAsync<string[]>("subscribe", cancellationToken, serverKey) is [var address, var publicKey, var secret]
            ? new NotificationAddress(Service, address, publicKey, secret)
            : null;
    }

    /// <inheritdoc />
    public Task RemoveAsync(Guid notificationId, CancellationToken cancellationToken = default) =>
        script.InvokeVoidAsync("remove", notificationId.ToString("D"));

    private void SetCanAsk(bool canAsk)
    {
        if (CanAsk == canAsk)
            return;

        CanAsk = canAsk;
        Changed?.Invoke();
    }
}
