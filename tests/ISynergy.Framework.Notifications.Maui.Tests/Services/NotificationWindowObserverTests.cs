using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Maui.Services;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Moq;

namespace ISynergy.Framework.Notifications.Maui.Tests.Services;

[TestClass]
public class NotificationWindowObserverTests
{
    private readonly Mock<INotificationService> _notifications = new();
    private NotificationWindowObserver _observer = null!;
    private readonly FakeTimeProvider _clock = new();
    private readonly Window _window = new();

    [TestInitialize]
    public void Initialize()
    {
        _observer = new NotificationWindowObserver(_notifications.Object, new NotificationClientOptions(), _clock);
        _observer.Observe(_window);
        _observer.Observe(_window);
    }

    [TestMethod]
    public void FirstWindow_StartsOnce() => _notifications.Verify(service => service.Start(), Times.Once);

    [TestMethod]
    public void LongAway_CountsAsOpening()
    {
        Leave(TimeSpan.FromMinutes(5));

        _notifications.Verify(service => service.Reopened(), Times.Once);
    }

    [TestMethod]
    public void ShortlyAway_OnlyLooksForNews()
    {
        Leave(TimeSpan.FromMinutes(4));

        _notifications.Verify(service => service.Reopened(), Times.Never);
        _notifications.Verify(service => service.Refresh(), Times.Once);
    }

    [TestMethod]
    public void Active_FollowsTheWindowsOfTheApplication()
    {
        var second = new Window();
        _observer.Observe(second);

        ((IWindow)_window).Activated();
        Assert.IsTrue(_observer.IsActive);

        // The system tells about the new window first.
        ((IWindow)second).Activated();
        ((IWindow)_window).Deactivated();
        Assert.IsTrue(_observer.IsActive);

        ((IWindow)second).Deactivated();
        Assert.IsFalse(_observer.IsActive);
    }

    private void Leave(TimeSpan duration)
    {
        ((IWindow)_window).Stopped();
        _clock.Advance(duration);
        ((IWindow)_window).Resumed();
    }
}
