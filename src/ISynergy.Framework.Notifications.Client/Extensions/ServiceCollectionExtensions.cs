using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Client.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Notifications.Client.Extensions;

/// <summary>
/// Registers the part that every kind of application shares.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers receiving notifications with a way to show them and a place to remember them. A MAUI application uses
    /// <c>UseNotifications</c> and a Blazor WebAssembly application <c>AddWebNotifications</c>; call this only for another
    /// kind of application, and start <see cref="INotificationService"/> yourself.
    /// </summary>
    /// <typeparam name="TPresenter">Shows a notification.</typeparam>
    /// <typeparam name="TStore">Remembers what the user did.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="options">The settings.</param>
    /// <param name="lifetime">The lifetime of the services: one per application, or one per scope.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddNotificationClient<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TPresenter,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TStore>(
        this IServiceCollection services,
        NotificationClientOptions options,
        ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TPresenter : class, INotificationPresenter
        where TStore : class, INotificationStore
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        services.AddLogging();
        services.AddHttpClient(NotificationApi.HttpClientName);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(options);

        services.TryAdd(ServiceDescriptor.Describe(typeof(TPresenter), typeof(TPresenter), lifetime));
        services.TryAdd(ServiceDescriptor.Describe(typeof(INotificationPresenter), provider => provider.GetRequiredService<TPresenter>(), lifetime));
        services.TryAdd(ServiceDescriptor.Describe(typeof(INotificationStore), typeof(TStore), lifetime));
        services.TryAdd(ServiceDescriptor.Describe(typeof(INotificationApi), typeof(NotificationApi), lifetime));
        services.TryAdd(ServiceDescriptor.Describe(typeof(INotificationConnection), typeof(NotificationConnection), lifetime));
        services.TryAdd(ServiceDescriptor.Describe(typeof(NotificationAccess), typeof(NotificationAccess), lifetime));
        services.TryAdd(ServiceDescriptor.Describe(typeof(NotificationRegistrar), typeof(NotificationRegistrar), lifetime));
        services.TryAdd(ServiceDescriptor.Describe(typeof(INotificationService), typeof(NotificationService), lifetime));

        return services;
    }
}
