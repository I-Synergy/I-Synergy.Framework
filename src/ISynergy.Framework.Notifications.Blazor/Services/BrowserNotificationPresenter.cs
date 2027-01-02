using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;

namespace ISynergy.Framework.Notifications.Blazor.Services;

/// <summary>
/// Hands a notification to the <c>NotificationHost</c> on the page and waits for the answer.
/// </summary>
internal sealed class BrowserNotificationPresenter : INotificationPresenter
{
    private TaskCompletionSource _attached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource<NotificationResults>? _answer;
    private Func<Task>? _changed;

    /// <summary>Gets the notification that is shown now.</summary>
    public NotificationPrompt? Current { get; private set; }

    /// <summary>Connects the host on the page.</summary>
    /// <param name="changed">Called when <see cref="Current"/> changed.</param>
    public void Attach(Func<Task> changed)
    {
        _changed = changed;
        _attached.TrySetResult();
    }

    /// <summary>Disconnects the host, for example because another layout is shown. An open notification is shown again there.</summary>
    /// <param name="changed">The function that was attached.</param>
    public void Detach(Func<Task> changed)
    {
        // The host of the next layout can come before the previous one goes.
        if (_changed != changed)
            return;

        _changed = null;
        _attached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Answer(NotificationResults.None);
    }

    /// <summary>Passes the answer of the user on.</summary>
    /// <param name="result">What the user did.</param>
    public void Answer(NotificationResults result) => _answer?.TrySetResult(result);

    /// <inheritdoc />
    public async Task<NotificationResults> ShowAsync(NotificationPrompt prompt, CancellationToken cancellationToken = default)
    {
        await _attached.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

        _answer = new TaskCompletionSource<NotificationResults>(TaskCreationOptions.RunContinuationsAsynchronously);
        Current = prompt;

        try
        {
            await NotifyAsync().ConfigureAwait(false);
            return await _answer.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Current = null;
            _answer = null;
            await NotifyAsync().ConfigureAwait(false);
        }
    }

    private Task NotifyAsync() => _changed?.Invoke() ?? Task.CompletedTask;
}
