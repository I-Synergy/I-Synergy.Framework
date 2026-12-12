using System.Threading;
using System.Threading.Tasks;
using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;

namespace ISynergy.Framework.Skills.Ui.StandIns;

// Stand-in types for the generic constraints of the head bootstrapper methods. The skill's snippets only name
// them, and they must be concrete classes (TryAddSingleton<ExampleService>() needs one). Each carries a single
// harmless member; the examples never resolve or use it. This file is compiled into the MAUI example project and
// linked into the WinUI, WPF and UiBlazor example projects. Never instantiated by the examples.

public sealed class ExampleResources
{
    public string Name { get; } = nameof(ExampleResources);
}

public sealed class ExampleService
{
    public string Name { get; } = nameof(ExampleService);
}

public sealed class ExampleContext : IContext
{
    public IProfile? Profile { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public TimeZoneInfo? TimeZone => throw new NotSupportedException();

    public bool IsAuthenticated => throw new NotSupportedException();

    public Dictionary<string, object> Properties => throw new NotSupportedException();
}

public sealed class ExampleCommonServices : ICommonServices
{
    public ILanguageService LanguageService => throw new NotSupportedException();

    public IInfoService InfoService => throw new NotSupportedException();

    public IBusyService BusyService => throw new NotSupportedException();

    public IMessengerService MessengerService => throw new NotSupportedException();

    public IExceptionHandlerService ExceptionHandlerService => throw new NotSupportedException();

    public void RestartApplication() => throw new NotSupportedException();

    public void QuitApplication() => throw new NotSupportedException();
}

public sealed class ExampleExceptionHandlerService : IExceptionHandlerService
{
    public void HandleException(Exception exception) => throw new NotSupportedException();
}

public sealed class ExampleSettingsService : ISettingsService
{
    public void ClearSettings() => throw new NotSupportedException();

    public ILocalSettings LocalSettings => throw new NotSupportedException();

    public IRoamingSettings RoamingSettings => throw new NotSupportedException();

    public IGlobalSettings GlobalSettings => throw new NotSupportedException();

    public void LoadLocalSettings() => throw new NotSupportedException();

    public bool SaveLocalSettings() => throw new NotSupportedException();

    public Task LoadRoamingSettingsAsync() => throw new NotSupportedException();

    public Task<bool> SaveRoamingSettingsAsync() => throw new NotSupportedException();

    public Task<int> AddOrUpdateGlobalSettingsAsync(IGlobalSettings e, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task LoadGlobalSettingsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public T GetGlobalSetting<T>(string name, T defaultvalue) where T : IComparable<T> => throw new NotSupportedException();
}
