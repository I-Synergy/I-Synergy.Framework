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
    private readonly string _key = $"isynergy.notifications.{options.Application}";
    private string? _fallback;
    private bool _blocked;

    /// <inheritdoc />
    public async ValueTask<string?> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (_blocked)
            return _fallback;

        try
        {
            return await script.InvokeAsync<string?>("localStorage.getItem", cancellationToken, _key).ConfigureAwait(false);
        }
        catch (JSException exception)
        {
            Block(exception);
            return _fallback;
        }
    }

    /// <inheritdoc />
    public async ValueTask WriteAsync(string value, CancellationToken cancellationToken = default)
    {
        _fallback = value;

        if (_blocked)
            return;

        try
        {
            await script.InvokeVoidAsync("localStorage.setItem", cancellationToken, _key, value).ConfigureAwait(false);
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
