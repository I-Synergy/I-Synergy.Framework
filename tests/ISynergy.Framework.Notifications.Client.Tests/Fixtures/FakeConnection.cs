using ISynergy.Framework.Notifications.Client.Abstractions;

namespace ISynergy.Framework.Notifications.Client.Tests.Fixtures;

internal sealed class FakeConnection : INotificationConnection
{
    public int Runs { get; private set; }

    public Action<string?>? Signal { get; private set; }

    public async Task RunAsync(Func<Task<string?>> accessToken, Action<string?> changed, CancellationToken cancellationToken)
    {
        Runs++;
        Signal = changed;
        await Task.Delay(Timeout.Infinite, cancellationToken);
    }
}
