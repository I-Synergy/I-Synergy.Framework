using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <inheritdoc cref="INotificationServerBuilder" />
internal sealed class NotificationServerBuilder(IServiceCollection services) : INotificationServerBuilder
{
    /// <inheritdoc />
    public IServiceCollection Services { get; } = services;
}
