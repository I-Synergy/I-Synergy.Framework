using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace ISynergy.Framework.Notifications.Blazor.Components;

/// <summary>
/// Shows the notifications of the application as a pop-up, and starts receiving them.
/// </summary>
public sealed partial class NotificationHost
{
    private ElementReference _dialog;
    private DotNetObjectReference<NotificationHost>? _reference;
    private NotificationPrompt? _prompt;
    private Guid? _opened;
    private bool _choosing;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Presenter.Detach(OnChangedAsync);

        try
        {
            if (_reference is not null)
                await Script.InvokeVoidAsync("unlisten");
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            // The page is already gone.
        }

        _reference?.Dispose();
    }

    /// <summary>Called by the script when a notification of the browser arrived or was clicked.</summary>
    /// <param name="opened">Whether the user clicked it, which counts as opening the application.</param>
    [JSInvokable]
    public void OnNotified(bool opened)
    {
        if (opened)
            Notifications.Reopened();
        else
            Notifications.Refresh();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                Presenter.Attach(OnChangedAsync);
                Notifications.Start();

                _reference = DotNetObjectReference.Create(this);
                await Script.InvokeVoidAsync("listen", _reference);
            }

            if (_prompt is not null && _opened != _prompt.Id)
            {
                _opened = _prompt.Id;
                await Script.InvokeVoidAsync("open", _dialog);
            }
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            Logger.LogWarning(exception, "The pop-up with a notification cannot be shown in this browser");
        }
    }

    private Task OnChangedAsync() => InvokeAsync(() =>
    {
        _prompt = Presenter.Current;
        _choosing = false;

        if (_prompt is null)
            _opened = null;

        StateHasChanged();
    });

    private void Answer(NotificationResults result) => Presenter.Answer(result);

    /// <summary>Loads the newest version of the application.</summary>
    private async Task ReloadAsync()
    {
        Presenter.Answer(NotificationResults.ActionOpened);

        try
        {
            await Script.InvokeVoidAsync("reload");
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            Logger.LogWarning(exception, "The application could not be loaded again");
        }
    }

    private static string Direction(NotificationPrompt prompt) => prompt.IsRightToLeft ? "rtl" : "ltr";
}
