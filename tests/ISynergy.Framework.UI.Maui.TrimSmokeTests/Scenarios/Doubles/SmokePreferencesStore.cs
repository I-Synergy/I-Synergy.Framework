using Microsoft.Maui.Storage;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// In-memory <see cref="IPreferences"/> for the smoke scenarios, so the preference round-trip does not depend on the
/// platform's settings store.
/// </summary>
public sealed class SmokePreferencesStore : IPreferences
{
    private readonly Dictionary<string, object> _values = new();

    /// <inheritdoc />
    public bool ContainsKey(string key, string? sharedName = null) => _values.ContainsKey(key);

    /// <inheritdoc />
    public void Remove(string key, string? sharedName = null) => _values.Remove(key);

    /// <inheritdoc />
    public void Clear(string? sharedName = null) => _values.Clear();

    /// <inheritdoc />
    public void Set<T>(string key, T value, string? sharedName = null) => _values[key] = value!;

    /// <inheritdoc />
    public T Get<T>(string key, T defaultValue, string? sharedName = null) =>
        _values.TryGetValue(key, out var value) && value is T typed ? typed : defaultValue;
}
