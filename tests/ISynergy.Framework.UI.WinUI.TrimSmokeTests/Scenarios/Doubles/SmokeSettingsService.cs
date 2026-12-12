using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// <see cref="ISettingsService"/> for the smoke scenarios, backed by in-memory settings stores.
/// </summary>
public sealed class SmokeSettingsService : ISettingsService
{
    /// <inheritdoc />
    public ILocalSettings LocalSettings { get; } = new SmokeLocalSettings();

    /// <inheritdoc />
    public IRoamingSettings RoamingSettings { get; } = new SmokeRoamingSettings();

    /// <inheritdoc />
    public IGlobalSettings GlobalSettings { get; } = new SmokeGlobalSettings();

    /// <inheritdoc />
    public void ClearSettings()
    {
    }

    /// <inheritdoc />
    public void LoadLocalSettings()
    {
    }

    /// <inheritdoc />
    public bool SaveLocalSettings() => true;

    /// <inheritdoc />
    public Task LoadRoamingSettingsAsync() => Task.CompletedTask;

    /// <inheritdoc />
    public Task<bool> SaveRoamingSettingsAsync() => Task.FromResult(true);

    /// <inheritdoc />
    public Task<int> AddOrUpdateGlobalSettingsAsync(IGlobalSettings e, CancellationToken cancellationToken = default) => Task.FromResult(0);

    /// <inheritdoc />
    public Task LoadGlobalSettingsAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc />
    public T GetGlobalSetting<T>(string name, T defaultvalue) where T : IComparable<T> => defaultvalue;
}
