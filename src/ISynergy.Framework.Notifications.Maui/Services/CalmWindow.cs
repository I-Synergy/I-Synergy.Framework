using Microsoft.Maui.Controls;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// Finds the right moment to ask the user something.
/// </summary>
internal static class CalmWindow
{
    /// <summary>How often is looked.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Waits for a window that shows the same page for a moment and has no dialog open. That leaves the start of the
    /// application, a sign-in and a question of the application itself alone. Call it on the main thread.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The window.</returns>
    public static async Task<Window> WaitAsync(CancellationToken cancellationToken)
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
}
