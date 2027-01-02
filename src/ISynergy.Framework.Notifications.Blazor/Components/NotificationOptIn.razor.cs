using ISynergy.Framework.Notifications.Client.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using System.Globalization;

namespace ISynergy.Framework.Notifications.Blazor.Components;

/// <summary>
/// The button that allows notifications of the browser while the page is closed.
/// </summary>
public sealed partial class NotificationOptIn
{
    /// <summary>Gets or sets extra CSS classes.</summary>
    [Parameter]
    public string? Class { get; set; }

    private static NotificationLabels Labels => NotificationLabels.For(CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture);

    /// <inheritdoc />
    public void Dispose() => SystemNotifications.Changed -= OnChanged;

    /// <inheritdoc />
    protected override void OnInitialized() => SystemNotifications.Changed += OnChanged;

    private void OnChanged() => _ = InvokeAsync(StateHasChanged);

    private async Task AskAsync()
    {
        try
        {
            // Nothing may come before this call: a browser only asks right after the click.
            await SystemNotifications.AskAsync();
            Notifications.Refresh();
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            Logger.LogWarning(exception, "The browser could not ask for permission to show notifications");
        }
    }
}
