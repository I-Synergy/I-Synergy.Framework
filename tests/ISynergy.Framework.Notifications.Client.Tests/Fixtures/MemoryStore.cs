using ISynergy.Framework.Notifications.Client.Abstractions;

namespace ISynergy.Framework.Notifications.Client.Tests.Fixtures;

internal sealed class MemoryStore : INotificationStore
{
    public string? Value { get; set; }

    public ValueTask<string?> ReadAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(Value);

    public ValueTask WriteAsync(string value, CancellationToken cancellationToken = default)
    {
        Value = value;
        return ValueTask.CompletedTask;
    }
}
