using ISynergy.Framework.Notifications.Client.Abstractions;
using System.Collections.Concurrent;

namespace ISynergy.Framework.Notifications.Client.Tests.Fixtures;

internal sealed class MemoryStore : INotificationStore
{
    public ConcurrentDictionary<string, string> Texts { get; } = [];

    /// <summary>What the user answered.</summary>
    public string? Value
    {
        get => Texts.GetValueOrDefault("answers");
        set => Texts["answers"] = value!;
    }

    public ValueTask<string?> ReadAsync(string key, CancellationToken cancellationToken = default) => ValueTask.FromResult(Texts.GetValueOrDefault(key));

    public ValueTask WriteAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        Texts[key] = value;
        return ValueTask.CompletedTask;
    }
}
