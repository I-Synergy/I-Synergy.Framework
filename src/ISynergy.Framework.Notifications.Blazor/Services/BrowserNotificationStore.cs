using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Options;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace ISynergy.Framework.Notifications.Blazor.Services;

/// <summary>
/// Remembers what the user did in the local storage of the browser. When the browser blocks that, it remembers it until
/// the page is closed.
/// </summary>
internal sealed class BrowserNotificationStore(
    IJSRuntime script,
    NotificationClientOptions options,
    ILogger<BrowserNotificationStore> logger) : INotificationStore
{
    private readonly string _prefix = $"isynergy.notifications.{options.Application}.";
    private readonly Dictionary<string, string> _fallback = [];
    private bool _blocked;

    /// <inheritdoc />
    public async ValueTask<string?> ReadAsync(string key, CancellationToken cancellationToken = default)
    {
        if (_blocked)
            return _fallback.GetValueOrDefault(key);

        try
        {
            return await script.InvokeAsync<string?>("localStorage.getItem", cancellationToken, _prefix + key).ConfigureAwait(false);
        }
        catch (JSException exception)
        {
            Block(exception);
            return _fallback.GetValueOrDefault(key);
        }
    }

    /// <inheritdoc />
    public async ValueTask WriteAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        _fallback[key] = value;

        if (_blocked)
            return;

        try
        {
            await script.InvokeVoidAsync("localStorage.setItem", cancellationToken, _prefix + key, value).ConfigureAwait(false);
        }
        catch (JSException exception)
        {
            Block(exception);
        }
    }

    private void Block(JSException exception)
    {
        _blocked = true;
        logger.LogDebug(exception, "The local storage is not available; answers to notifications are kept until the page closes");
    }
}
