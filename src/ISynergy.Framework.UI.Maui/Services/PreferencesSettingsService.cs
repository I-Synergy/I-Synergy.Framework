using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Messages;
using ISynergy.Framework.UI.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Stores the local settings in MAUI <see cref="IPreferences"/> and the first-run flag of the global settings, so an
/// application only adds what is specific to it.
/// </summary>
/// <typeparam name="TLocalSettings">The local settings type. Its public read-write properties are the stored settings.</typeparam>
/// <typeparam name="TGlobalSettings">The global settings type. Only <see cref="IGlobalSettings.IsFirstRun"/> is stored.</typeparam>
/// <remarks>
/// <para>
/// <b>Storage.</b> Each setting is stored under its property name. <see cref="bool"/>, <see cref="int"/>,
/// <see cref="long"/>, <see cref="double"/>, <see cref="float"/>, <see cref="string"/>, <see cref="DateTime"/> and
/// <see cref="DateTimeOffset"/> (and their nullable forms) are stored as native preference values. Every other type,
/// including the enum <see cref="Core.Enumerations.Themes"/> and <see cref="List{T}"/> of <see cref="string"/>, is stored
/// as JSON. A null value is not written, so the previously stored value stays.
/// </para>
/// <para>
/// <b>Metadata.</b> JSON types are resolved from source-generated metadata only; no reflection-based serializer is used.
/// The framework covers its own types. An application passes its <see cref="JsonSerializerContext"/> instances for its
/// additional types, or overrides <see cref="ResolveJsonTypeInfo"/> to supply a single <see cref="JsonTypeInfo"/>.
/// </para>
/// <para>
/// <b>Failures.</b> Each setting is read and written on its own. A setting that cannot be read keeps its default and
/// the others still load; a setting that cannot be written is logged with its name, the others still save, and
/// <see cref="SaveLocalSettings"/> returns <c>false</c>.
/// </para>
/// </remarks>
public abstract class PreferencesSettingsService<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TLocalSettings,
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TGlobalSettings>
    : ISettingsService, IReloadable
    where TLocalSettings : class, ILocalSettings, new()
    where TGlobalSettings : class, IGlobalSettings, new()
{
    private const string IsFirstRunKey = nameof(IGlobalSettings.IsFirstRun);

    private readonly ILogger _logger;
    private readonly IPreferences _preferences;
    private readonly JsonSerializerContext[] _additionalContexts;

    private readonly TLocalSettings _localSettings;
    private IRoamingSettings? _roamingSettings;
    private bool _roamingSettingsCreated;
    private TGlobalSettings? _globalSettings;

    /// <summary>
    /// Initializes a new instance of the <see cref="PreferencesSettingsService{TLocalSettings, TGlobalSettings}"/> class.
    /// </summary>
    /// <param name="messengerService">The messenger. The settings reload when a user signs in.</param>
    /// <param name="logger">The logger. Failures are logged with the name of the setting.</param>
    /// <param name="preferences">The preferences store. When <c>null</c>, <see cref="Preferences.Default"/> is used.</param>
    /// <param name="additionalContexts">The application's source-generated contexts, for the types the framework does not cover.</param>
    protected PreferencesSettingsService(
        IMessengerService messengerService,
        ILogger logger,
        IPreferences? preferences = null,
        params JsonSerializerContext[] additionalContexts)
    {
        ArgumentNullException.ThrowIfNull(messengerService);
        ArgumentNullException.ThrowIfNull(logger);

        _logger = logger;
        _preferences = preferences ?? Preferences.Default;
        _additionalContexts = additionalContexts ?? [];

        _localSettings = new TLocalSettings();
        _globalSettings = new TGlobalSettings();

        _logger.LogTrace("{ServiceType} instance created", GetType().Name);

        LoadLocalSettings();
        LoadFirstRun();

        messengerService.Register<UserSignedInMessage>(this, OnUserSignedIn, keepTargetAlive: true);
    }

    /// <summary>Gets the local settings.</summary>
    public TLocalSettings LocalSettings => _localSettings;

    /// <summary>
    /// Gets the roaming settings, or <c>null</c> after <see cref="ClearSettings"/>. Created on first access, so
    /// <see cref="CreateRoamingSettings"/> is not called from the constructor.
    /// </summary>
    public IRoamingSettings RoamingSettings
    {
        get
        {
            if (!_roamingSettingsCreated)
            {
                _roamingSettings = CreateRoamingSettings();
                _roamingSettingsCreated = true;
            }

            return _roamingSettings!;
        }
    }

    /// <summary>Gets the global settings, or <c>null</c> after <see cref="ClearSettings"/>.</summary>
    public TGlobalSettings GlobalSettings => _globalSettings!;

    ILocalSettings ISettingsService.LocalSettings => _localSettings;

    IGlobalSettings ISettingsService.GlobalSettings => _globalSettings!;

    /// <summary>
    /// Creates the roaming settings object that <see cref="RoamingSettings"/> returns. The base class stores no roaming
    /// setting, so the default is an empty object. Override to return the application's own roaming settings type.
    /// </summary>
    /// <returns>The roaming settings object.</returns>
    protected virtual IRoamingSettings CreateRoamingSettings() => new NotStoredRoamingSettings();

    /// <summary>
    /// Resolves the JSON metadata for a type that is stored as JSON. The framework's own types are resolved first, then the
    /// contexts passed to the constructor. Override to supply a single <see cref="JsonTypeInfo"/>.
    /// </summary>
    /// <param name="type">The setting type.</param>
    /// <returns>The metadata, or <c>null</c> when no context knows the type.</returns>
    protected virtual JsonTypeInfo? ResolveJsonTypeInfo(Type type)
    {
        var typeInfo = PreferencesJsonContext.Default.GetTypeInfo(type);

        if (typeInfo is not null)
            return typeInfo;

        foreach (var context in _additionalContexts)
        {
            typeInfo = context.GetTypeInfo(type);

            if (typeInfo is not null)
                return typeInfo;
        }

        return null;
    }

    /// <inheritdoc />
    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        LoadLocalSettings();
        await LoadGlobalSettingsAsync(cancellationToken);
    }

    private async void OnUserSignedIn(UserSignedInMessage message)
    {
        try
        {
            await ReloadAsync();
        }
        catch (Exception exception)
        {
            // An async void handler reports an unhandled exception on the synchronization context, which can end the app.
            _logger.LogError(exception, "Settings could not be reloaded after sign-in.");
        }
    }

    private void LoadFirstRun()
    {
        if (_globalSettings is not null)
            _globalSettings.IsFirstRun = _preferences.Get(IsFirstRunKey, true);
    }

    /// <inheritdoc />
    public void LoadLocalSettings()
    {
        foreach (var property in GetSettingProperties())
        {
            try
            {
                if (!_preferences.ContainsKey(property.Name))
                    continue;

                var value = ReadValue(property);

                if (value is not null)
                    property.SetValue(_localSettings, value);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Setting {SettingName} could not be read and keeps its default value.", property.Name);
            }
        }
    }

    /// <inheritdoc />
    public bool SaveLocalSettings()
    {
        var success = true;

        foreach (var property in GetSettingProperties())
        {
            try
            {
                var value = property.GetValue(_localSettings);

                if (value is null)
                    continue;

                WriteValue(property, value);
            }
            catch (Exception exception)
            {
                success = false;
                _logger.LogError(exception, "Setting {SettingName} could not be saved.", property.Name);
            }
        }

        return success;
    }

    /// <inheritdoc />
    /// <exception cref="NotImplementedException">Roaming settings are not stored by this service. Override to store them.</exception>
    public virtual Task LoadRoamingSettingsAsync() =>
        throw new NotImplementedException("Roaming settings are not stored by PreferencesSettingsService. Override LoadRoamingSettingsAsync to store them.");

    /// <inheritdoc />
    /// <exception cref="NotImplementedException">Roaming settings are not stored by this service. Override to store them.</exception>
    public virtual Task<bool> SaveRoamingSettingsAsync() =>
        throw new NotImplementedException("Roaming settings are not stored by PreferencesSettingsService. Override SaveRoamingSettingsAsync to store them.");

    /// <inheritdoc />
    public Task<int> AddOrUpdateGlobalSettingsAsync(IGlobalSettings e, CancellationToken cancellationToken = default)
    {
        _preferences.Set(IsFirstRunKey, e.IsFirstRun);
        return Task.FromResult(1);
    }

    /// <inheritdoc />
    public Task LoadGlobalSettingsAsync(CancellationToken cancellationToken = default)
    {
        LoadFirstRun();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public T GetGlobalSetting<T>(string name, T defaultvalue) where T : IComparable<T> =>
        _globalSettings!.GetPropertyValue(name, defaultvalue);

    /// <inheritdoc />
    public void ClearSettings()
    {
        _globalSettings = null;
        _roamingSettings = null;
        _roamingSettingsCreated = true;
    }

    /// <summary>
    /// Gets the properties that are stored: public, read-write, non-indexed, and declared by the application. Members
    /// that the framework's base classes declare (dirty tracking, validation and so on) are not settings.
    /// </summary>
    private static IEnumerable<PropertyInfo> GetSettingProperties() =>
        typeof(TLocalSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property =>
                property.GetMethod?.IsPublic == true &&
                property.SetMethod?.IsPublic == true &&
                property.GetIndexParameters().Length == 0 &&
                property.DeclaringType?.Assembly != typeof(ILocalSettings).Assembly);

    private object? ReadValue(PropertyInfo property)
    {
        var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

        if (IsNativePreference(targetType))
            return ReadNativeValue(property.Name, targetType);

        var json = _preferences.Get<string?>(property.Name, null);

        if (string.IsNullOrEmpty(json))
            return null;

        var typeInfo = RequireJsonTypeInfo(targetType);
        return JsonSerializer.Deserialize(json, typeInfo);
    }

    private void WriteValue(PropertyInfo property, object value)
    {
        var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

        if (!IsNativePreference(targetType))
        {
            var typeInfo = RequireJsonTypeInfo(targetType);
            _preferences.Set<string?>(property.Name, JsonSerializer.Serialize(value, typeInfo));
            return;
        }

        switch (value)
        {
            case string text:
                _preferences.Set(property.Name, text);
                break;
            case int number:
                _preferences.Set(property.Name, number);
                break;
            case bool flag:
                _preferences.Set(property.Name, flag);
                break;
            case long number:
                _preferences.Set(property.Name, number);
                break;
            case double number:
                _preferences.Set(property.Name, number);
                break;
            case float number:
                _preferences.Set(property.Name, number);
                break;
            case DateTime moment:
                _preferences.Set(property.Name, moment);
                break;
            case DateTimeOffset moment:
                _preferences.Set(property.Name, moment);
                break;
            default:
                throw new InvalidOperationException($"The value of type {value.GetType().FullName} has no native preference representation.");
        }
    }

    private object? ReadNativeValue(string name, Type targetType)
    {
        if (targetType == typeof(string)) return _preferences.Get<string?>(name, null);
        if (targetType == typeof(int)) return _preferences.Get(name, default(int));
        if (targetType == typeof(bool)) return _preferences.Get(name, default(bool));
        if (targetType == typeof(long)) return _preferences.Get(name, default(long));
        if (targetType == typeof(double)) return _preferences.Get(name, default(double));
        if (targetType == typeof(float)) return _preferences.Get(name, default(float));
        if (targetType == typeof(DateTime)) return _preferences.Get(name, default(DateTime));
        if (targetType == typeof(DateTimeOffset)) return _preferences.Get(name, default(DateTimeOffset));

        throw new InvalidOperationException($"The type {targetType.FullName} is not a native preference type.");
    }

    private JsonTypeInfo RequireJsonTypeInfo(Type type) =>
        ResolveJsonTypeInfo(type) ?? throw new InvalidOperationException(
            $"No JSON metadata for the setting type {type.FullName}. Pass a JsonSerializerContext that lists it to the settings service.");

    private static bool IsNativePreference(Type type) =>
        type == typeof(string) ||
        type == typeof(int) ||
        type == typeof(bool) ||
        type == typeof(long) ||
        type == typeof(double) ||
        type == typeof(float) ||
        type == typeof(DateTime) ||
        type == typeof(DateTimeOffset);
}
