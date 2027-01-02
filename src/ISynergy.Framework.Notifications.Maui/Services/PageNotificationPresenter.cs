using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;
using ISynergy.Framework.Notifications.Maui.Pages;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// Shows a notification as a page over the application.
/// </summary>
internal sealed class PageNotificationPresenter(ILauncher launcher, ILogger<PageNotificationPresenter> logger) : INotificationPresenter
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    /// <inheritdoc />
    public Task<NotificationResults> ShowAsync(NotificationPrompt prompt, CancellationToken cancellationToken = default) =>
        MainThread.InvokeOnMainThreadAsync(() => ShowOnMainThreadAsync(prompt, cancellationToken));

    private async Task<NotificationResults> ShowOnMainThreadAsync(NotificationPrompt prompt, CancellationToken cancellationToken)
    {
        var window = await WaitForWindowAsync(cancellationToken);
        var page = new NotificationPage(prompt, OpenAsync);

        await window.Navigation.PushModalAsync(page, animated: false);

        try
        {
            // An application that replaces its first page, for example after signing in, takes the pop-up away with it.
            while (!page.Answer.IsCompleted && window.Navigation.ModalStack.Contains(page))
                await Task.WhenAny(page.Answer, Task.Delay(CheckInterval, cancellationToken));

            cancellationToken.ThrowIfCancellationRequested();

            return page.Answer.IsCompleted ? await page.Answer : NotificationResults.None;
        }
        finally
        {
            await CloseAsync(window, page);
        }
    }

    /// <summary>
    /// Waits for a window that shows the same page for a moment and has no dialog open. That leaves the start of the
    /// application, a sign-in and a question of the application itself alone.
    /// </summary>
    private static async Task<Window> WaitForWindowAsync(CancellationToken cancellationToken)
    {
        Page? previous = null;

        while (true)
        {
            var window = Application.Current?.Windows.FirstOrDefault(candidate => candidate.Page is not null);
            var page = window?.Page;

            if (page is { IsLoaded: true } && ReferenceEquals(page, previous) && window!.Navigation.ModalStack.Count == 0)
                return window;

            previous = page;
            await Task.Delay(CheckInterval, cancellationToken);
        }
    }

    private async Task CloseAsync(Window window, NotificationPage page)
    {
        try
        {
            // Only the page on top can be closed. Anything that was opened over the pop-up goes first.
            while (window.Navigation.ModalStack.Count > 0 && !ReferenceEquals(window.Navigation.ModalStack[^1], page))
            {
                if (!window.Navigation.ModalStack.Contains(page))
                    return;

                await Task.Delay(CheckInterval);
            }

            if (window.Navigation.ModalStack.Contains(page))
                await window.Navigation.PopModalAsync(animated: false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            // The window closed in the meantime.
            logger.LogDebug(exception, "The pop-up of a notification was already closed");
        }
    }

    private async Task<bool> OpenAsync(Uri address)
    {
        try
        {
            return await launcher.OpenAsync(address);
        }
        catch (Exception exception)
        {
            // No application on the device opens it. The pop-up stays, so the user can still answer.
            logger.LogWarning(exception, "The page of a notification could not be opened");
            return false;
        }
    }
}
