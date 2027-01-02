using ISynergy.Framework.Notifications.Enumerations;
using System.Reflection;

namespace ISynergy.Framework.Notifications.Client.Options;

/// <summary>
/// What an application sets to receive notifications.
/// </summary>
public class NotificationClientOptions
{
    /// <summary>
    /// Gets or sets the address of the server that sends the notifications, for example <c>https://identity.example.com</c>.
    /// Without an address nothing is fetched, so an environment without a server leaves it empty.
    /// </summary>
    public string Server { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the code under which the server knows this application.
    /// </summary>
    public string Application { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the version of the application, which decides whether a notification for older versions is shown.
    /// The registration for MAUI and for Blazor fills it in; set it only to report another version.
    /// </summary>
    public string? Version { get; set; } = GetAssemblyVersion();

    /// <summary>
    /// Gets or sets the platform the application runs on. The registration for MAUI and for Blazor fills it in.
    /// </summary>
    public NotificationPlatforms Platform { get; set; }

    /// <summary>
    /// Gets or sets the address of the application in its store, which the Update button opens. Without an address the
    /// button is left out. A web application needs none: there the button loads the newest version.
    /// </summary>
    public string? StoreUrl { get; set; }

    /// <summary>
    /// Gets or sets how often the lists are fetched while the application is open. It is the safety net for a signal that
    /// did not arrive. Defaults to 15 minutes.
    /// </summary>
    public TimeSpan RefreshInterval { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Gets or sets how long an application must have been in the background before its return counts as opening it, which
    /// shows a snoozed notification again. Defaults to 5 minutes, so that a visit to another screen does not.
    /// </summary>
    public TimeSpan ReopenedAfter { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Gets or sets a value indicating whether the operating system or the browser also shows a notification while the
    /// application is closed. It works when the server can send to this platform and the user allows it. Defaults to
    /// <see langword="true"/>.
    /// </summary>
    public bool SystemNotifications { get; set; } = true;

    /// <summary>
    /// Gets the function that supplies the access token of the signed-in user, or <see langword="null"/> when the
    /// application has no accounts.
    /// </summary>
    public Func<IServiceProvider, CancellationToken, Task<string?>>? AccessTokenProvider { get; private set; }

    /// <summary>
    /// Receives the notifications of the signed-in user too. Without this, only notifications for everyone and for the
    /// application arrive.
    /// </summary>
    /// <param name="provider">
    /// Returns a valid access token, or <see langword="null"/> when nobody is signed in. It is called often and must not
    /// ask the user anything. Signing in and out is noticed by itself, within a minute.
    /// </param>
    public void UseAccessToken(Func<IServiceProvider, CancellationToken, Task<string?>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        AccessTokenProvider = provider;
    }

    /// <summary>Gets a value indicating whether the options name a server and an application.</summary>
    internal bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Application)
        && Uri.TryCreate(Server, UriKind.Absolute, out var server)
        && (server.Scheme == Uri.UriSchemeHttps || server.Scheme == Uri.UriSchemeHttp);

    private static string? GetAssemblyVersion() => Assembly.GetEntryAssembly()?.GetName().Version?.ToString();
}
