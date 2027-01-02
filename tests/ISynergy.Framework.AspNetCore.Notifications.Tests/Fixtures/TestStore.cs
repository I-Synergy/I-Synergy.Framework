using ISynergy.Framework.Notifications.Client.Abstractions;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;

public sealed class TestStore : INotificationStore
{
    private string? _value;

    public ValueTask<string?> ReadAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(_value);

    public ValueTask WriteAsync(string value, CancellationToken cancellationToken = default)
    {
        _value = value;
        return ValueTask.CompletedTask;
    }
}
