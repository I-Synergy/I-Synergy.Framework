using Foundation;
using Microsoft.Maui;
using UIKit;

namespace ISynergy.Framework.Notifications.Maui;

/// <summary>
/// The base class for the <c>AppDelegate</c> of an application on iOS and Mac Catalyst, in place of
/// <see cref="MauiUIApplicationDelegate"/>. The system gives the address for notifications only to this object.
/// </summary>
public abstract class NotificationAppDelegate : MauiUIApplicationDelegate
{
    private static TaskCompletionSource<string>? _token;

    /// <summary>Receives the address of this installation.</summary>
    /// <param name="application">The application.</param>
    /// <param name="deviceToken">The address.</param>
    [Export("application:didRegisterForRemoteNotificationsWithDeviceToken:")]
    public void RegisteredForRemoteNotifications(UIApplication application, NSData deviceToken)
    {
        ArgumentNullException.ThrowIfNull(deviceToken);
        _token?.TrySetResult(Convert.ToHexStringLower(deviceToken.ToArray()));
    }

    /// <summary>Receives why there is no address, for example because the application is not signed for notifications.</summary>
    /// <param name="application">The application.</param>
    /// <param name="error">The reason.</param>
    [Export("application:didFailToRegisterForRemoteNotificationsWithError:")]
    public void FailedToRegisterForRemoteNotifications(UIApplication application, NSError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        _token?.TrySetException(new NSErrorException(error));
    }

    /// <summary>Asks the system for the address. Call it on the main thread.</summary>
    internal static Task<string> RequestTokenAsync()
    {
        _token = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        UIApplication.SharedApplication.RegisterForRemoteNotifications();
        return _token.Task;
    }
}
