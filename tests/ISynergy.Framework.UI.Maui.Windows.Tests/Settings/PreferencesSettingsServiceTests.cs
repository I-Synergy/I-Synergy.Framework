using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Messages;
using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using ISynergy.Framework.UI.Services;
using Microsoft.Maui.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.UI.Maui.Settings;

/// <summary>
/// Tests the preferences settings service on the JIT. The preferences are an in-memory store, so no running app is needed.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class PreferencesSettingsServiceTests
{
    private static readonly string[] ExpectedUsers = ["ada", "grace"];

    public TestContext TestContext { get; set; } = null!;

    private SmokePreferencesStore _store = null!;
    private Mock<IMessengerService> _messenger = null!;
    private CapturingLogger _logger = null!;

    [TestInitialize]
    public void Setup()
    {
        _store = new SmokePreferencesStore();
        _messenger = new Mock<IMessengerService>();
        _logger = new CapturingLogger();
    }

    private SmokeRoundTripSettingsService CreateService() =>
        new(_messenger.Object, _logger, _store);

    private SettingsServiceWithoutContext CreateServiceWithoutContext() =>
        new(_messenger.Object, _logger, _store);

    [TestMethod]
    public void SaveAndLoad_EverySupportedType_RoundTrips()
    {
        var moment = new DateTime(2026, 12, 4, 9, 30, 0, DateTimeKind.Unspecified);
        var offsetMoment = new DateTimeOffset(2026, 12, 4, 9, 30, 0, TimeSpan.FromHours(1));
        var saved = CreateService();

        var values = saved.LocalSettings;
        values.Language = "nl-NL";
        values.IsFullscreen = true;
        values.Theme = Themes.Dark;
        values.MigrationVersion = 7;
        values.Counter = 1234567890123L;
        values.Ratio = 2.5d;
        values.Scale = 1.25f;
        values.Created = moment;
        values.Stamp = offsetMoment;
        values.Limit = 42;
        values.Flag = false;
        values.LongLimit = 99L;
        values.Weight = 0.5d;
        values.Zoom = 3.5f;
        values.LastSeen = moment;
        values.LastSeenOffset = offsetMoment;
        values.OptionalTheme = Themes.Light;
        values.Users = ["ada", "grace"];
        values.AppInfo = new SmokeAppInfo { Name = "Sample", Level = 3 };

        Assert.IsTrue(saved.SaveLocalSettings());

        var loaded = CreateService().LocalSettings;

        Assert.AreEqual("nl-NL", loaded.Language);
        Assert.IsTrue(loaded.IsFullscreen);
        Assert.AreEqual(Themes.Dark, loaded.Theme);
        Assert.AreEqual(7, loaded.MigrationVersion);
        Assert.AreEqual(1234567890123L, loaded.Counter);
        Assert.AreEqual(2.5d, loaded.Ratio);
        Assert.AreEqual(1.25f, loaded.Scale);
        Assert.AreEqual(moment, loaded.Created);
        Assert.AreEqual(offsetMoment, loaded.Stamp);
        Assert.AreEqual(42, loaded.Limit);
        Assert.IsFalse(loaded.Flag);
        Assert.AreEqual(99L, loaded.LongLimit);
        Assert.AreEqual(0.5d, loaded.Weight);
        Assert.AreEqual(3.5f, loaded.Zoom);
        Assert.AreEqual(moment, loaded.LastSeen);
        Assert.AreEqual(offsetMoment, loaded.LastSeenOffset);
        Assert.AreEqual(Themes.Light, loaded.OptionalTheme);
        Assert.AreSequenceEqual(ExpectedUsers, loaded.Users);
        Assert.IsNotNull(loaded.AppInfo);
        Assert.AreEqual("Sample", loaded.AppInfo.Name);
        Assert.AreEqual(3, loaded.AppInfo.Level);
    }

    [TestMethod]
    public void Load_OldRepresentation_ReadsEverySettingAsBefore()
    {
        var moment = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified);
        // Written the way the sample wrote it before the service moved into the framework.
        _store.Set("Language", "nl-NL");
        _store.Set("IsFullscreen", true);
        _store.Set("Theme", "2");
        _store.Set("Users", "[\"ada\",\"grace\"]");
        _store.Set("Limit", 5);
        _store.Set("Weight", 1.5d);
        _store.Set("Created", moment);
        _store.Set("OptionalTheme", "1");

        var loaded = CreateService().LocalSettings;

        Assert.AreEqual("nl-NL", loaded.Language);
        Assert.IsTrue(loaded.IsFullscreen);
        Assert.AreEqual(Themes.Dark, loaded.Theme);
        Assert.AreSequenceEqual(ExpectedUsers, loaded.Users);
        Assert.AreEqual(5, loaded.Limit);
        Assert.AreEqual(1.5d, loaded.Weight);
        Assert.AreEqual(moment, loaded.Created);
        Assert.AreEqual(Themes.Light, loaded.OptionalTheme);
    }

    [TestMethod]
    public void Save_SupportedTypes_WritesTheSameKeysAndRepresentation()
    {
        var service = CreateService();
        service.LocalSettings.Theme = Themes.Dark;
        service.LocalSettings.Users = ["ada", "grace"];
        service.LocalSettings.Limit = 5;

        Assert.IsTrue(service.SaveLocalSettings());

        Assert.AreEqual("2", _store.Get<string?>("Theme", null));
        Assert.AreEqual("[\"ada\",\"grace\"]", _store.Get<string?>("Users", null));
        Assert.AreEqual(5, _store.Get("Limit", -1));
    }

    [TestMethod]
    public void Save_ReadOnlyLocalSetting_IsNotStored()
    {
        var service = CreateService();
        service.LocalSettings.Theme = Themes.Light;

        Assert.IsTrue(service.SaveLocalSettings());

        Assert.IsFalse(_store.ContainsKey("IsLightThemeEnabled"));
    }

    [TestMethod]
    public void Save_TypeWithoutMetadata_LogsSettingNameAndKeepsOtherSettings()
    {
        var service = CreateServiceWithoutContext();
        service.LocalSettings.Language = "fr-FR";
        service.LocalSettings.AppInfo = new SmokeAppInfo { Name = "Sample", Level = 3 };

        Assert.IsFalse(service.SaveLocalSettings());

        Assert.Contains(m => m.Contains("AppInfo", StringComparison.Ordinal), _logger.Messages);
        Assert.AreEqual("fr-FR", _store.Get("Language", "en-US"));
        Assert.IsNull(_store.Get<string?>("AppInfo", null));
    }

    [TestMethod]
    public void Load_TypeWithoutMetadata_LogsSettingNameAndKeepsOtherSettings()
    {
        _store.Set("Language", "fr-FR");
        _store.Set("AppInfo", "{\"Name\":\"Sample\",\"Level\":3}");

        var loaded = CreateServiceWithoutContext().LocalSettings;

        Assert.AreEqual("fr-FR", loaded.Language);
        Assert.IsNull(loaded.AppInfo);
        Assert.Contains(m => m.Contains("AppInfo", StringComparison.Ordinal), _logger.Messages);
    }

    [TestMethod]
    public void Load_CorruptJsonValue_OnlyThatSettingKeepsItsDefault()
    {
        _store.Set("Language", "nl-NL");
        _store.Set("Theme", "2");
        _store.Set("Users", "[not json");

        var loaded = CreateService().LocalSettings;

        Assert.AreEqual("nl-NL", loaded.Language);
        Assert.AreEqual(Themes.Dark, loaded.Theme);
        Assert.IsEmpty(loaded.Users);
        Assert.Contains(m => m.Contains("Users", StringComparison.Ordinal), _logger.Messages);
    }

    [TestMethod]
    public void Save_NullNullableValue_LeavesStoredValueUnchanged()
    {
        _store.Set("Limit", 5);
        var service = CreateService();
        service.LocalSettings.Limit = null;

        Assert.IsTrue(service.SaveLocalSettings());

        Assert.AreEqual(5, _store.Get("Limit", -1));
    }

    [TestMethod]
    public void AddOrUpdateGlobalSettingsAsync_IsFirstRunFalse_IsLoadedByNewService()
    {
        var service = CreateService();
        var global = new SmokeGlobalSettings { IsFirstRun = false };

        service.AddOrUpdateGlobalSettingsAsync(global, TestContext.CancellationToken).GetAwaiter().GetResult();

        Assert.IsFalse(_store.Get("IsFirstRun", true));
        Assert.IsFalse(CreateService().GlobalSettings.IsFirstRun);
    }

    [TestMethod]
    public void Constructor_NoFirstRunStored_DefaultsIsFirstRunToTrue()
    {
        var service = CreateService();

        Assert.IsTrue(service.GlobalSettings.IsFirstRun);
    }

    [TestMethod]
    public void ClearSettings_CalledOnce_ClearsGlobalAndRoamingKeepsLocal()
    {
        var service = CreateService();

        service.ClearSettings();

        Assert.IsNull(service.GlobalSettings);
        Assert.IsNull(service.RoamingSettings);
        Assert.IsNotNull(service.LocalSettings);
    }

    [TestMethod]
    public void UserSignedIn_StoredLanguageChanged_ReloadsLocalSettings()
    {
        Action<UserSignedInMessage>? onSignedIn = null;
        _messenger
            .Setup(m => m.Register<UserSignedInMessage>(It.IsAny<object>(), It.IsAny<Action<UserSignedInMessage>>(), It.IsAny<bool>()))
            .Callback<object, Action<UserSignedInMessage>, bool>((_, action, _) => onSignedIn = action);

        var service = CreateService();
        _store.Set("Language", "de-DE");

        Assert.IsNotNull(onSignedIn);
        onSignedIn.Invoke(new UserSignedInMessage(Mock.Of<IProfile>()));

        Assert.AreEqual("de-DE", service.LocalSettings.Language);
    }

    [TestMethod]
    public void UserSignedIn_ReloadFails_IsLoggedAndNotRaisedOnTheSynchronizationContext()
    {
        Action<UserSignedInMessage>? onSignedIn = null;
        _messenger
            .Setup(m => m.Register<UserSignedInMessage>(It.IsAny<object>(), It.IsAny<Action<UserSignedInMessage>>(), It.IsAny<bool>()))
            .Callback<object, Action<UserSignedInMessage>, bool>((_, action, _) => onSignedIn = action);

        var preferences = new FailingPreferences();
        _ = new SmokeRoundTripSettingsService(_messenger.Object, _logger, preferences);
        preferences.FailReads = true;

        var context = new RecordingSynchronizationContext();
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context);

        try
        {
            Assert.IsNotNull(onSignedIn);

            // Act
            onSignedIn.Invoke(new UserSignedInMessage(Mock.Of<IProfile>()));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        // Assert
        Assert.AreEqual(0, context.Exceptions.Count, "The reload failure escaped the async void sign-in handler.");
        Assert.IsTrue(_logger.Messages.Any(message => message.Contains("sign-in", StringComparison.OrdinalIgnoreCase)), "The reload failure was not logged.");
    }

    [TestMethod]
    public void SettingsInterfaces_LocalSettings_ReturnsTheSameInstance()
    {
        var service = CreateService();
        ISettingsService asInterface = service;

        Assert.AreSame(service.LocalSettings, asInterface.LocalSettings);
    }

    [TestMethod]
    public void SettingsInterfaces_RoamingAndGlobalSettings_ReturnTheSameInstances()
    {
        var service = CreateService();
        ISettingsService asInterface = service;

        Assert.AreSame(service.RoamingSettings, asInterface.RoamingSettings);
        Assert.AreSame(service.GlobalSettings, asInterface.GlobalSettings);
    }

    [TestMethod]
    public async Task LoadRoamingSettingsAsync_Default_ThrowsNotImplementedBecauseRoamingIsNotStored()
    {
        var service = CreateService();

        await Assert.ThrowsExactlyAsync<NotImplementedException>(service.LoadRoamingSettingsAsync);
    }

    [TestMethod]
    public async Task SaveRoamingSettingsAsync_Default_ThrowsNotImplementedBecauseRoamingIsNotStored()
    {
        var service = CreateService();

        await Assert.ThrowsExactlyAsync<NotImplementedException>(service.SaveRoamingSettingsAsync);
    }

    [TestMethod]
    public void GetGlobalSetting_ExistingProperty_ReturnsTheStoredValue()
    {
        var service = CreateService();
        service.GlobalSettings.Decimals = 4;

        Assert.AreEqual(4, service.GetGlobalSetting("Decimals", 9));
    }

    [TestMethod]
    public void Load_EmptyJsonValue_KeepsTheDefaultWithoutLoggingAnError()
    {
        _store.Set("Users", string.Empty);

        var loaded = CreateService().LocalSettings;

        Assert.IsEmpty(loaded.Users);
        Assert.DoesNotContain(m => m.Contains("Users", StringComparison.Ordinal), _logger.Messages);
    }

    [TestMethod]
    public void Constructor_NullAdditionalContexts_LogsTheSettingWithoutMetadataInsteadOfFailing()
    {
        _store.Set("AppInfo", "{\"Name\":\"Sample\",\"Level\":3}");

        var service = new SettingsServiceWithNullContexts(_messenger.Object, _logger, _store);

        Assert.IsNull(service.LocalSettings.AppInfo);
        Assert.Contains(m => m.Contains("AppInfo", StringComparison.Ordinal), _logger.Messages);
    }
}
