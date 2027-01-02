using ISynergy.Framework.Notifications.Client.Abstractions;
using System.Collections.Concurrent;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;

public sealed class TestStore : INotificationStore
{
    private readonly ConcurrentDictionary<string, string> _texts = [];

    public ValueTask<string?> ReadAsync(string key, CancellationToken cancellationToken = default) => ValueTask.FromResult(_texts.GetValueOrDefault(key));

    public ValueTask WriteAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        _texts[key] = value;
        return ValueTask.CompletedTask;
    }
}
