using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;
using System.Threading.Channels;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;

public sealed class TestPresenter : INotificationPresenter
{
    public Channel<NotificationPrompt> Shown { get; } = Channel.CreateUnbounded<NotificationPrompt>();

    public async Task<NotificationResults> ShowAsync(NotificationPrompt prompt, CancellationToken cancellationToken = default)
    {
        await Shown.Writer.WriteAsync(prompt, cancellationToken);
        return NotificationResults.Confirmed;
    }
}
