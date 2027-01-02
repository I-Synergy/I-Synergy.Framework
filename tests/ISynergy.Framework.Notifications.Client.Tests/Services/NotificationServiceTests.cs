using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Client.Services;
using ISynergy.Framework.Notifications.Client.Tests.Fixtures;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace ISynergy.Framework.Notifications.Client.Tests.Services;

[TestClass]
public sealed class NotificationServiceTests : IAsyncDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeApi _api = new();
    private readonly FakeConnection _connection = new();
    private readonly FakePresenter _presenter = new();
    private readonly MemoryStore _store = new();
    private readonly FakeSystemNotifications _system = new();
    private readonly List<NotificationService> _services = [];
    private readonly NotificationClientOptions _options = new()
    {
        Server = "https://example.com",
        Application = "app",
        Version = "2.0.0",
        Platform = NotificationPlatforms.Android,
        StoreUrl = "https://store.example.com/app"
    };

    private string? _accessToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var service in _services)
            await service.DisposeAsync();
    }

    [TestMethod]
    public async Task Confirmed_IsReportedOnceAndNotShownAgain()
    {
        var message = Add();
        _presenter.Answers.Enqueue(NotificationResults.Confirmed);

        Start();
        await UntilAsync(() => _api.Confirmations.Count == 1);
        await StartAgainAsync();

        Assert.HasCount(1, _presenter.Shown);
        Assert.AreEqual((message.Id, (string?)null), _api.Confirmations.Single());
    }

    [TestMethod]
    [DataRow(NotificationResults.SnoozedForAnHour, 60)]
    [DataRow(NotificationResults.SnoozedForADay, 24 * 60)]
    public async Task Snoozed_ShowsAgainAfterThatTime(NotificationResults answer, int minutes)
    {
        Add();
        _presenter.Answers.Enqueue(answer);

        Start();
        await UntilAsync(() => _store.Value?.Contains("SnoozedUntil", StringComparison.OrdinalIgnoreCase) == true);

        await AdvanceAsync(TimeSpan.FromMinutes(minutes - 1));
        Assert.HasCount(1, _presenter.Shown);

        await AdvanceAsync(TimeSpan.FromMinutes(2));
        await UntilAsync(() => _presenter.Shown.Count == 2);
        Assert.IsEmpty(_api.Confirmations);
    }

    [TestMethod]
    public async Task Snoozed_ShowsAgainWhenTheApplicationStarts()
    {
        Add();
        _presenter.Answers.Enqueue(NotificationResults.SnoozedForADay);

        Start();
        await UntilAsync(() => _store.Value is not null);
        await StartAgainAsync();

        await UntilAsync(() => _presenter.Shown.Count == 2);
    }

    [TestMethod]
    public async Task Snoozed_ShowsAgainWhenTheUserReturns()
    {
        Add();
        _presenter.Answers.Enqueue(NotificationResults.SnoozedForADay);

        var service = Start();
        await UntilAsync(() => _store.Value is not null);
        service.Reopened();

        await UntilAsync(() => _presenter.Shown.Count == 2);
    }

    [TestMethod]
    public async Task DisappearedWithoutAnswer_ShowsAgain()
    {
        Add();
        _presenter.Answers.Enqueue(NotificationResults.None);

        Start();
        await UntilAsync(() => _presenter.Shown.Count == 1);
        await UntilAsync(() => _presenter.Shown.Count == 2, TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    public async Task Signal_FetchesRightAway()
    {
        Start();
        await UntilAsync(() => _api.Fetches == 1 && _connection.Signal is not null);

        Add();
        _connection.Signal!();

        await UntilAsync(() => _presenter.Shown.Count == 1, TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    public async Task ListThatMissesAMessageOnce_DoesNotShowItAgain()
    {
        var message = Add();
        _presenter.Answers.Enqueue(NotificationResults.Confirmed);
        Start();
        await UntilAsync(() => _api.Confirmations.Count == 1);

        _api.Public.Clear();
        await StartAgainAsync();
        _api.Public.Add(message);
        await StartAgainAsync();

        Assert.HasCount(1, _presenter.Shown);
    }

    [TestMethod]
    public async Task OldAnswers_AreForgotten()
    {
        var message = Add();
        _presenter.Answers.Enqueue(NotificationResults.Confirmed);
        Start();
        await UntilAsync(() => _api.Confirmations.Count == 1);
        await _services[0].DisposeAsync();

        _api.Public.Clear();
        _clock.Advance(TimeSpan.FromDays(181));
        Start();

        await UntilAsync(() => _store.Value?.Contains(message.Id.ToString(), StringComparison.Ordinal) == false);
    }

    [TestMethod]
    public async Task Offline_ConfirmationIsReportedLater()
    {
        var message = Add();
        Start();
        await UntilAsync(() => _presenter.Shown.Count == 1);
        await _services[0].DisposeAsync();

        _presenter.Answers.Enqueue(NotificationResults.Confirmed);
        var service = Start();
        await UntilAsync(() => _api.Confirmations.Count == 1);

        // The same again, now without a network at the moment of the answer.
        _store.Value = _store.Value!.Replace("\"Reported\":true", "\"Reported\":false", StringComparison.OrdinalIgnoreCase);
        Assert.Contains("false", _store.Value);
        _api.IsOffline = true;
        service.Refresh();
        await AdvanceAsync(TimeSpan.FromSeconds(5));
        Assert.HasCount(1, _api.Confirmations);

        _api.IsOffline = false;
        await UntilAsync(() => _api.Confirmations.Count == 2, TimeSpan.FromSeconds(30));
        Assert.AreEqual(message.Id, _api.Confirmations[1].Id);
    }

    [TestMethod]
    public async Task PersonalList_Refused_StillShowsTheOthers()
    {
        _accessToken = "token";
        _api.RefusesPersonal = true;
        Add();

        Start();

        await UntilAsync(() => _presenter.Shown.Count == 1);
    }

    [TestMethod]
    public async Task ConfirmedOnAnotherDevice_IsNotShown()
    {
        _accessToken = "token";
        var message = Add();
        _api.Personal["token"] = new PersonalNotificationList([], [message.Id]);

        Start();
        await UntilAsync(() => _api.Fetches == 1);
        await AdvanceAsync(TimeSpan.FromSeconds(5));

        Assert.IsEmpty(_presenter.Shown);
    }

    [TestMethod]
    public async Task SignIn_IsNoticedAndConnectsAgain()
    {
        var personal = Create();
        _api.Personal["token"] = new PersonalNotificationList([personal], []);

        Start();
        await UntilAsync(() => _api.Fetches == 1 && _connection.Runs == 1);

        _accessToken = "token";
        _presenter.Answers.Enqueue(NotificationResults.Confirmed);
        await UntilAsync(() => _api.Confirmations.Count == 1, TimeSpan.FromSeconds(30));

        Assert.AreEqual((personal.Id, "token"), _api.Confirmations.Single());
        Assert.AreEqual(2, _connection.Runs);
    }

    [TestMethod]
    public async Task SignOut_HidesWhatWasForTheUser()
    {
        _accessToken = "token";
        _api.Personal["token"] = new PersonalNotificationList([Create()], []);
        _presenter.Answers.Enqueue(NotificationResults.SnoozedForAnHour);

        Start();
        await UntilAsync(() => _presenter.Shown.Count == 1);

        _accessToken = null;
        await UntilAsync(() => _connection.Runs == 2, TimeSpan.FromSeconds(30));
        await AdvanceAsync(TimeSpan.FromHours(2));

        Assert.HasCount(1, _presenter.Shown);
    }

    [TestMethod]
    public async Task UpdateOpened_ReturnsUntilTheVersionIsInstalled()
    {
        Add(message => message with { Action = NotificationActions.Update, OlderThanVersion = "2.1" });
        _presenter.Answers.Enqueue(NotificationResults.ActionOpened);

        Start();
        await UntilAsync(() => _store.Value is not null);
        Assert.AreEqual("https://store.example.com/app", _presenter.Shown.Single().ActionUrl?.AbsoluteUri);
        Assert.IsEmpty(_api.Confirmations);

        _options.Version = "2.1.0";
        await StartAgainAsync();
        Assert.HasCount(1, _presenter.Shown);
    }

    [TestMethod]
    public async Task LinkOpened_CountsAsConfirmed()
    {
        Add(message => message with { Action = NotificationActions.Link, ActionUrl = "https://example.com/news" });
        _presenter.Answers.Enqueue(NotificationResults.ActionOpened);

        Start();

        await UntilAsync(() => _api.Confirmations.Count == 1);
    }

    [TestMethod]
    [DataRow("http://example.com")]
    [DataRow("javascript:alert(1)")]
    [DataRow(null)]
    public async Task UnsafeLink_ShowsNoButton(string? address)
    {
        Add(message => message with { Action = NotificationActions.Link, ActionUrl = address });

        Start();
        await UntilAsync(() => _presenter.Shown.Count == 1);

        Assert.AreEqual(NotificationActions.None, _presenter.Shown.Single().Action);
        Assert.IsNull(_presenter.Shown.Single().ActionUrl);
    }

    [TestMethod]
    public async Task OtherPlatform_IsNotShown()
    {
        Add(message => message with { Platforms = NotificationPlatforms.Web });

        Start();
        await UntilAsync(() => _api.Fetches == 1);
        await AdvanceAsync(TimeSpan.FromSeconds(5));

        Assert.IsEmpty(_presenter.Shown);
    }

    [TestMethod]
    public async Task SeveralMessages_ShowOneAfterAnother()
    {
        var second = Add(message => message with { StartsAt = _clock.GetUtcNow().AddHours(-1) });
        var first = Add(message => message with { StartsAt = _clock.GetUtcNow().AddHours(-2) });

        _presenter.Answers.Enqueue(NotificationResults.Confirmed);
        Start();
        await UntilAsync(() => _presenter.Shown.Count == 2);

        Assert.AreSequenceEqual(new[] { first.Id, second.Id }, _presenter.Shown.Select(prompt => prompt.Id).ToArray());
    }

    [TestMethod]
    public async Task NotConfigured_DoesNothing()
    {
        _options.Server = string.Empty;
        Add();

        Start();
        await AdvanceAsync(TimeSpan.FromMinutes(20));

        Assert.AreEqual(0, _api.Fetches);
    }

    [TestMethod]
    public async Task DamagedStore_CountsAsNothingStored()
    {
        _store.Value = "{ not json";
        Add();

        Start();

        await UntilAsync(() => _presenter.Shown.Count == 1);
    }

    [TestMethod]
    public async Task Device_IsRegisteredOnceWithWhatTheServerNeeds()
    {
        Start();
        await UntilAsync(() => _api.Registrations.Count == 1);
        await StartAgainAsync();

        var (registration, accessToken) = _api.Registrations.Single();
        Assert.IsNull(accessToken);
        Assert.AreNotEqual(Guid.Empty, registration.DeviceId);
        Assert.AreEqual(new NotificationAddress(NotificationPushServices.Google, "address-1"), registration.Address);
        Assert.AreEqual(NotificationPlatforms.Android, registration.Platform);
        Assert.AreEqual("2.0.0", registration.Version);
    }

    [TestMethod]
    public async Task Device_IsRegisteredAgainAfterADay()
    {
        Start();
        await UntilAsync(() => _api.Registrations.Count == 1);

        await AdvanceAsync(TimeSpan.FromDays(1) + TimeSpan.FromMinutes(1));
        await UntilAsync(() => _api.Registrations.Count == 2, TimeSpan.FromMinutes(1));

        Assert.AreEqual(_api.Registrations[0].Registration.DeviceId, _api.Registrations[1].Registration.DeviceId);
    }

    [TestMethod]
    public async Task Device_FollowsTheAccount()
    {
        Start();
        await UntilAsync(() => _api.Registrations.Count == 1);

        _accessToken = "token";
        await UntilAsync(() => _api.Registrations.Count == 2, TimeSpan.FromSeconds(30));
        _accessToken = null;
        await UntilAsync(() => _api.Registrations.Count == 3, TimeSpan.FromSeconds(30));

        Assert.AreSequenceEqual(new[] { null, "token", null }, _api.Registrations.Select(registration => registration.AccessToken).ToArray());
        Assert.AreEqual(1, _api.Registrations.Select(registration => registration.Registration.DeviceId).Distinct().Count());
    }

    [TestMethod]
    public async Task Device_NewAddressIsRegisteredWhenTheUserReturns()
    {
        var service = Start();
        await UntilAsync(() => _api.Registrations.Count == 1);

        _system.Address = "address-2";
        service.Refresh();

        await UntilAsync(() => _api.Registrations.Count == 2);
        Assert.AreEqual("address-2", _api.Registrations[1].Registration.Address.Value);

        // The address of another device, after a backup was put back there. The first device keeps its own registration.
        Assert.AreNotEqual(_api.Registrations[0].Registration.DeviceId, _api.Registrations[1].Registration.DeviceId);
    }

    [TestMethod]
    public async Task Device_ServerWithoutThePushService_NeverAsksTheUser()
    {
        _api.PushServices = [NotificationPushServices.Apple];
        Start();
        await UntilAsync(() => _api.Fetches == 1);
        await AdvanceAsync(TimeSpan.FromMinutes(30));

        Assert.AreEqual(0, _system.Asked);
        Assert.IsEmpty(_api.Registrations);
    }

    [TestMethod]
    public async Task Device_SwitchedOffByTheApplication_NeverAsksTheUser()
    {
        _options.SystemNotifications = false;
        Start();
        await UntilAsync(() => _api.Fetches == 1);
        await AdvanceAsync(TimeSpan.FromMinutes(30));

        Assert.AreEqual(0, _system.Asked);
    }

    [TestMethod]
    public async Task Device_WithoutPermission_IsNotRegistered()
    {
        _system.Address = null;
        Start();
        await UntilAsync(() => _system.Asked > 0 && _api.Fetches == 1);
        await AdvanceAsync(TimeSpan.FromMinutes(1));

        Assert.IsEmpty(_api.Registrations);
    }

    [TestMethod]
    public async Task Device_FailureIsTriedAgainAndLeavesThePopUpAlone()
    {
        _system.Fails = true;
        Add();
        Start();
        await UntilAsync(() => _presenter.Shown.Count == 1 && _system.Asked > 0);

        _system.Fails = false;
        await UntilAsync(() => _api.Registrations.Count == 1, TimeSpan.FromMinutes(1));
    }

    [TestMethod]
    public async Task Shown_RemovesTheNotificationOfTheSystem()
    {
        var message = Add();
        Start();
        await UntilAsync(() => _presenter.Shown.Count == 1);

        Assert.AreSequenceEqual(new[] { message.Id }, _system.Removed.ToArray());
    }

    private NotificationService Start()
    {
        _options.UseAccessToken((_, _) => Task.FromResult(_accessToken));

        var access = new NotificationAccess(_options, new ServiceCollection().BuildServiceProvider(), NullLogger<NotificationAccess>.Instance);
        var service = new NotificationService(
            _options,
            _api,
            _connection,
            _store,
            _presenter,
            access,
            new NotificationRegistrar(_options, _api, _store, [_system], access, _clock, NullLogger<NotificationRegistrar>.Instance),
            _clock,
            NullLogger<NotificationService>.Instance);

        _services.Add(service);
        service.Start();
        return service;
    }

    /// <summary>Closes the application, opens it again and waits until it had the time to show something.</summary>
    private async Task StartAgainAsync()
    {
        await _services[^1].DisposeAsync();
        var fetches = _api.Fetches;

        Start();
        await UntilAsync(() => _api.Fetches > fetches);
        await AdvanceAsync(TimeSpan.FromSeconds(5));
    }

    private NotificationMessage Add(Func<NotificationMessage, NotificationMessage>? change = null)
    {
        var message = Create();
        message = change?.Invoke(message) ?? message;
        _api.Public.Add(message);
        return message;
    }

    private NotificationMessage Create() => new()
    {
        Id = Guid.NewGuid(),
        Texts = new Dictionary<string, NotificationText> { ["en"] = new("Title", "Body") },
        StartsAt = _clock.GetUtcNow().AddMinutes(-1)
    };

    /// <summary>Moves the clock in small steps, so that every wait that starts on the way ends as well.</summary>
    private async Task AdvanceAsync(TimeSpan duration)
    {
        var step = duration < TimeSpan.FromMinutes(5) ? duration : TimeSpan.FromMinutes(5);

        for (var passed = TimeSpan.Zero; passed < duration; passed += step)
        {
            _clock.Advance(duration - passed < step ? duration - passed : step);
            await Task.Delay(15);
        }
    }

    /// <summary>Waits for something to happen, and moves the clock while it does not.</summary>
    private async Task UntilAsync(Func<bool> condition, TimeSpan? advance = null)
    {
        var deadline = DateTime.UtcNow + Patience;

        while (!condition())
        {
            Assert.IsLessThan(deadline, DateTime.UtcNow, "It did not happen in time.");

            if (advance is { } step)
                _clock.Advance(step);

            await Task.Delay(10);
        }
    }
}
