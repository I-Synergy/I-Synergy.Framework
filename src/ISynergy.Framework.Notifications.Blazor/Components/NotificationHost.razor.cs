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
    private IJSObjectReference? _module;
    private NotificationPrompt? _prompt;
    private Guid? _opened;
    private bool _choosing;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Presenter.Detach(OnChangedAsync);

        if (_module is null)
            return;

        try
        {
            await _module.DisposeAsync();
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            // The page is already gone.
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                _module = await Script.InvokeAsync<IJSObjectReference>("import", "./_content/I-Synergy.Framework.Notifications.Blazor/notifications.js");
                Presenter.Attach(OnChangedAsync);
                Notifications.Start();
            }

            if (_module is not null && _prompt is not null && _opened != _prompt.Id)
            {
                _opened = _prompt.Id;
                await _module.InvokeVoidAsync("open", _dialog);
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
            if (_module is not null)
                await _module.InvokeVoidAsync("reload");
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException)
        {
            Logger.LogWarning(exception, "The application could not be loaded again");
        }
    }

    private static string Direction(NotificationPrompt prompt) => prompt.IsRightToLeft ? "rtl" : "ltr";
}
