using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.AspNetCore.Notifications.Abstractions;

/// <summary>
/// Adds ways to deliver notifications to the notification server.
/// </summary>
public interface INotificationServerBuilder
{
    /// <summary>Gets the services of the application.</summary>
    IServiceCollection Services { get; }
}
