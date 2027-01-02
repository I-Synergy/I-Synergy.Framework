namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <summary>
/// The groups of the live connection. The prefix keeps them apart from the groups of the monitor hub itself.
/// </summary>
internal static class NotificationChannels
{
    /// <summary>Every connection.</summary>
    public const string Everyone = "notifications:everyone";

    /// <summary>The connections of one application.</summary>
    public static string ForApplication(string application) => $"notifications:application:{application.ToLowerInvariant()}";

    /// <summary>The connections of one signed-in user.</summary>
    public static string ForUser(Guid userId) => $"notifications:user:{userId:N}";
}
