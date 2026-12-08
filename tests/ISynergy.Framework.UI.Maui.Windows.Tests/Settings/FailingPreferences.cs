using Microsoft.Maui.Storage;

namespace ISynergy.Framework.UI.Maui.Settings;

/// <summary>
/// An <see cref="IPreferences"/> whose reads fail once <see cref="FailReads"/> is set, to simulate a settings store that
/// becomes unavailable after the service has been created.
/// </summary>
internal sealed class FailingPreferences : IPreferences
{
    /// <summary>Gets or sets a value indicating whether reads throw.</summary>
    public bool FailReads { get; set; }

    /// <inheritdoc />
    public bool ContainsKey(string key, string? sharedName = null) => false;

    /// <inheritdoc />
    public void Remove(string key, string? sharedName = null)
    {
    }

    /// <inheritdoc />
    public void Clear(string? sharedName = null)
    {
    }

    /// <inheritdoc />
    public void Set<T>(string key, T value, string? sharedName = null)
    {
    }

    /// <inheritdoc />
    public T Get<T>(string key, T defaultValue, string? sharedName = null) =>
        FailReads ? throw new IOException("The settings store is unavailable.") : defaultValue;
}
