using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.UI.Extensions;

/// <summary>
/// Extensions for the MAUI <see cref="Microsoft.Maui.Controls.Window"/>.
/// </summary>
internal static class WindowExtensions
{
    private static readonly TimeSpan DefaultPopTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Closes all modal pages of the window, top first. A dialog closes through its view model; any other page is popped.
    /// Call it on the UI thread.
    /// </summary>
    /// <param name="window">The window that owns the modal pages.</param>
    /// <param name="logger">The logger for pages that could not be closed normally.</param>
    /// <param name="popTimeout">The time a page gets to leave the screen. The default is 5 seconds.</param>
    /// <returns>
    /// <see langword="false"/> when a view model refused to close; otherwise <see langword="true"/>, also when a page
    /// could not be popped, so that a failure never prevents the window from closing.
    /// </returns>
    internal static async Task<bool> CloseModalPagesAsync(this Microsoft.Maui.Controls.Window window, ILogger logger, TimeSpan? popTimeout = null)
    {
        var timeout = popTimeout ?? DefaultPopTimeout;

        // Dialogs whose view model failed to close; these are popped without asking the view model again.
        var failedDialogs = new HashSet<Page>();

        while (window.Navigation.ModalStack.LastOrDefault() is { } page)
        {
            if (!failedDialogs.Contains(page) && page is Controls.Window { ViewModel: { IsDisposed: false } viewModel })
            {
                if (!await CloseDialogAsync(window, page, viewModel, failedDialogs, timeout, logger))
                    return false;
            }
            else if (!await PopPageAsync(window, page, timeout, logger))
            {
                return true;
            }
        }

        return true;
    }

    /// <summary>
    /// Closes a dialog through its view model and waits until its page has left the screen.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> when the view model refused to close. A dialog whose view model failed is added to
    /// <paramref name="failedDialogs"/> instead.
    /// </returns>
    private static async Task<bool> CloseDialogAsync(Microsoft.Maui.Controls.Window window, Page page, IViewModel viewModel, HashSet<Page> failedDialogs, TimeSpan timeout, ILogger logger)
    {
        var popped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnModalPopped(object? sender, ModalPoppedEventArgs e)
        {
            if (ReferenceEquals(e.Modal, page))
                popped.TrySetResult();
        }

        // Subscribe first: the page can be gone before CloseAsync returns.
        window.ModalPopped += OnModalPopped;

        try
        {
            try
            {
                // No timeout here, the view model may be asking the user something.
                await viewModel.CloseAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error closing dialog {DialogType}", page.GetType().Name);
                failedDialogs.Add(page);
            }

            // The dialog service takes the page off the stack while Closed is raised. ModalPopped follows after the native pop.
            if (window.Navigation.ModalStack.Contains(page))
                return failedDialogs.Contains(page);

            await popped.Task.WaitAsync(timeout);
        }
        catch (TimeoutException ex)
        {
            logger.LogWarning(ex, "Dialog {DialogType} was closed, but did not leave the screen in time", page.GetType().Name);
        }
        finally
        {
            window.ModalPopped -= OnModalPopped;
        }

        return true;
    }

    /// <summary>
    /// Pops the top modal page without animation.
    /// </summary>
    /// <returns><see langword="false"/> when the page could not be popped.</returns>
    private static async Task<bool> PopPageAsync(Microsoft.Maui.Controls.Window window, Page page, TimeSpan timeout, ILogger logger)
    {
        try
        {
            // Controls.Window calls CloseAsync of its view model when it is popped. That call has already failed or the view
            // model is disposed, and a late Closed event would make the dialog service pop the next page.
            if (page is Controls.Window)
                page.BindingContext = null;

            await window.Navigation.PopModalAsync(false).WaitAsync(timeout);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error popping modal page {PageType}", page.GetType().Name);
            return false;
        }

        if (!window.Navigation.ModalStack.Contains(page))
            return true;

        logger.LogWarning("Modal page {PageType} is still open after it was popped", page.GetType().Name);
        return false;
    }
}
