using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;
using System.Collections.Concurrent;

namespace ISynergy.Framework.Notifications.Client.Tests.Fixtures;

internal sealed class FakePresenter : INotificationPresenter
{
    public ConcurrentQueue<NotificationPrompt> Shown { get; } = new();

    public ConcurrentQueue<NotificationResults> Answers { get; } = new();

    public async Task<NotificationResults> ShowAsync(NotificationPrompt prompt, CancellationToken cancellationToken = default)
    {
        Shown.Enqueue(prompt);

        if (Answers.TryDequeue(out var answer))
            return answer;

        await Task.Delay(Timeout.Infinite, cancellationToken);
        return NotificationResults.None;
    }
}
