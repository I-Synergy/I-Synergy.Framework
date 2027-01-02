using Android.App;
using Android.Gms.Extensions;
using AndroidX.Core.App;
using Firebase;
using Firebase.Messaging;
using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Models;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Maui.Options;
using ISynergy.Framework.Notifications.Models;
using Microsoft.Maui.ApplicationModel;
using System.Globalization;
using Context = Android.Content.Context;

[assembly: UsesPermission(Android.Manifest.Permission.PostNotifications)]

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// The notifications of Android, through Firebase Cloud Messaging.
/// </summary>
internal sealed class PlatformSystemNotifications(MauiNotificationOptions options) : ISystemNotifications
{
    /// <summary>The version that first asks the user for permission.</summary>
    private const int Tiramisu = 33;

    /// <summary>The number under which Firebase shows a notification with a tag.</summary>
    private const int FirebaseNotificationId = 0;

    private static Context Context => Android.App.Application.Context;

    /// <summary>A file and not a preference, because a backup must not take it to a new device.</summary>
    private static string AskedFile => Path.Combine(Context.NoBackupFilesDir!.AbsolutePath, $"{NotificationTags.AndroidChannel}_asked");

    /// <inheritdoc />
    public NotificationPushServices Service => options.Firebase.IsConfigured ? NotificationPushServices.Google : NotificationPushServices.None;

    /// <summary>Connects with the Firebase project. Android also starts the application for this when a notification arrives.</summary>
    /// <param name="options">The settings.</param>
    public static void Prepare(MauiNotificationOptions options)
    {
        if (!options.Firebase.IsConfigured)
            return;

        CreateChannel();

        // An application that uses Firebase for something else may already have made the connection.
        if (FirebaseApp.GetApps(Context).Count > 0)
            return;

        FirebaseApp.InitializeApp(
            Context,
            new FirebaseOptions.Builder()
                .SetProjectId(options.Firebase.ProjectId)
                .SetApplicationId(options.Firebase.ApplicationId)
                .SetApiKey(options.Firebase.ApiKey)
                .SetGcmSenderId(options.Firebase.SenderId)
                .Build());
    }

    /// <inheritdoc />
    public async Task<NotificationAddress?> GetAddressAsync(NotificationPushSettings settings, CancellationToken cancellationToken = default)
    {
        // Again, because the application can have another language now.
        CreateChannel();

        if (!await IsAllowedAsync(cancellationToken).ConfigureAwait(false))
            return null;

        var token = await FirebaseMessaging.Instance.GetToken().AsAsync<Java.Lang.String>().WaitAsync(cancellationToken).ConfigureAwait(false);
        return new NotificationAddress(NotificationPushServices.Google, token.ToString());
    }

    /// <inheritdoc />
    public Task RemoveAsync(Guid notificationId, CancellationToken cancellationToken = default)
    {
        NotificationManagerCompat.From(Context)?.Cancel(NotificationTags.For(notificationId), FirebaseNotificationId);
        return Task.CompletedTask;
    }

    private static async Task<bool> IsAllowedAsync(CancellationToken cancellationToken)
    {
        if (NotificationManagerCompat.From(Context)?.AreNotificationsEnabled() == true)
            return true;

        // Before this version the user can only have switched them off.
        if (!OperatingSystem.IsAndroidVersionAtLeast(Tiramisu) || File.Exists(AskedFile))
            return false;

        return await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            await CalmWindow.WaitAsync(cancellationToken);
            await File.WriteAllBytesAsync(AskedFile, [], cancellationToken);
            return await Permissions.RequestAsync<Permissions.PostNotifications>() == PermissionStatus.Granted;
        }).ConfigureAwait(false);
    }

    /// <summary>Makes the channel, or gives it its name in the language of now.</summary>
    private static void CreateChannel()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return;

        var name = NotificationLabels.For(CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture).Messages;
        using var channel = new NotificationChannel(NotificationTags.AndroidChannel, name, NotificationImportance.High);
        (Context.GetSystemService(Context.NotificationService) as NotificationManager)?.CreateNotificationChannel(channel);
    }
}
