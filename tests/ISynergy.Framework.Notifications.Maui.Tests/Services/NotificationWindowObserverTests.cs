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
    private readonly FakeTimeProvider _clock = new();
    private readonly Window _window = new();

    [TestInitialize]
    public void Initialize()
    {
        var observer = new NotificationWindowObserver(_notifications.Object, new NotificationClientOptions(), _clock);
        observer.Observe(_window);
        observer.Observe(_window);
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

    private void Leave(TimeSpan duration)
    {
        ((IWindow)_window).Stopped();
        _clock.Advance(duration);
        ((IWindow)_window).Resumed();
    }
}
