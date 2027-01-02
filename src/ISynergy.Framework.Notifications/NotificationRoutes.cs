namespace ISynergy.Framework.Notifications;

/// <summary>
/// The addresses of the notification server.
/// </summary>
public static class NotificationRoutes
{
    /// <summary>The list for everyone and for one application. Needs no sign-in.</summary>
    public const string Public = "/notifications/public";

    /// <summary>The list of the signed-in user.</summary>
    public const string Personal = "/notifications/personal";

    /// <summary>Confirms a notification; the identifier comes between this and <see cref="ConfirmSuffix"/>.</summary>
    public const string ConfirmPrefix = "/notifications/";

    /// <summary>The end of the address that confirms a notification.</summary>
    public const string ConfirmSuffix = "/confirm";

    /// <summary>Tells which push services reach a closed application. Needs no sign-in.</summary>
    public const string Push = "/notifications/push";

    /// <summary>Registers an installation of an application, to reach it while it is closed.</summary>
    public const string Devices = "/notifications/devices";

    /// <summary>The live connection.</summary>
    public const string Hub = "/monitor";

    /// <summary>The query parameter that carries the code of the application.</summary>
    public const string ApplicationParameter = "application";

    /// <summary>
    /// The request headers that a browser application sends to these addresses. A server on another origin allows them
    /// in its CORS policy.
    /// </summary>
    public static IReadOnlyList<string> RequestHeaders { get; } =
        ["Authorization", "Content-Type", "X-Requested-With", "X-SignalR-User-Agent"];

    /// <summary>
    /// Determines whether a path belongs to the notification server. A server that gives its CORS policy per path uses
    /// this to recognize them.
    /// </summary>
    /// <param name="path">The path of the request, without the query.</param>
    /// <returns><see langword="true"/> for the paths of the lists, the confirmation, the devices and the live connection.</returns>
    public static bool Contains(string? path)
    {
        if (path is null)
            return false;

        return Is(path, Public)
            || Is(path, Personal)
            || Is(path, Push)
            || Is(path, Devices)
            || Is(path, Hub)
            || Is(path, Hub + "/negotiate")
            || (path.StartsWith(ConfirmPrefix, StringComparison.OrdinalIgnoreCase)
                && path.EndsWith(ConfirmSuffix, StringComparison.OrdinalIgnoreCase)
                && path.Length > ConfirmPrefix.Length + ConfirmSuffix.Length
                && Guid.TryParse(path.AsSpan(ConfirmPrefix.Length, path.Length - ConfirmPrefix.Length - ConfirmSuffix.Length), out _));
    }

    private static bool Is(string path, string route) => string.Equals(path, route, StringComparison.OrdinalIgnoreCase);
}
