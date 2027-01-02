namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// What a push service answered.
/// </summary>
internal enum PushResults
{
    /// <summary>The service accepted the notification.</summary>
    Accepted,

    /// <summary>The device no longer exists for the service, for example because the application was removed.</summary>
    Gone,

    /// <summary>It did not work, which says nothing about the device.</summary>
    Failed
}
