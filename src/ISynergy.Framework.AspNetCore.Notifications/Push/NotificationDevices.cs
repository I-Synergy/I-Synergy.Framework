using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Configurations;
using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Keeps the installations in the database of the application.
/// </summary>
/// <typeparam name="TContext">The database context that holds the tables.</typeparam>
internal sealed class NotificationDevices<TContext>(
    TContext context,
    IEnumerable<INotificationPushChannel> channels,
    INotificationAudienceProvider audiences,
    IServiceProvider services,
    TimeProvider clock) : INotificationDevices
    where TContext : DbContext
{
    /// <inheritdoc />
    public async Task<NotificationPushSettings> GetSettingsAsync(string? application, CancellationToken cancellationToken)
    {
        if (application is null)
            return new NotificationPushSettings([], null);

        var available = channels.Where(channel => channel.CanReach(application)).Select(channel => channel.Service).ToList();
        var webKey = available.Contains(NotificationPushServices.Web) && services.GetService(typeof(IWebPushKeyStore)) is IWebPushKeyStore keys
            ? (await keys.GetAsync(cancellationToken).ConfigureAwait(false)).PublicKey
            : null;

        return new NotificationPushSettings(available, webKey);
    }

    /// <inheritdoc />
    public async Task<bool> RegisterAsync(string? application, NotificationDeviceRegistration registration, Guid? userId, CancellationToken cancellationToken)
    {
        if (application is null || !IsValid(application, registration))
            return false;

        var known = await audiences.GetApplicationsAsync(cancellationToken).ConfigureAwait(false);
        if (known.FirstOrDefault(candidate => string.Equals(candidate.Code, application, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return false;

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(registration.Address.Value)));
        var devices = context.Set<NotificationDevice>();

        // An application that was installed again has a new identifier but can have the same address.
        await devices
            .Where(row => row.AddressHash == hash && row.DeviceId != registration.DeviceId)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        var device = await devices.FirstOrDefaultAsync(row => row.DeviceId == registration.DeviceId, cancellationToken).ConfigureAwait(false);

        if (device is null)
        {
            device = new NotificationDevice { DeviceId = registration.DeviceId };
            devices.Add(device);
        }

        device.Application = target.Code;
        device.UserId = userId;
        device.Service = registration.Address.Service;
        device.Address = registration.Address.Value;
        device.AddressHash = hash;
        device.PublicKey = registration.Address.PublicKey;
        device.Secret = registration.Address.Secret;
        device.Platform = registration.Platform;
        device.Version = registration.Version;
        device.Language = registration.Language.ToLowerInvariant();
        device.SeenAt = clock.GetUtcNow();

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException) when (context.Entry(device).State == EntityState.Added)
        {
            // The same installation registered twice at the same moment, or the account was just deleted. Every opening of the
            // application registers again when something is missing.
            context.Entry(device).State = EntityState.Detached;
            return await devices.AsNoTracking().AnyAsync(row => row.DeviceId == registration.DeviceId, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    private bool IsValid(string application, NotificationDeviceRegistration registration)
    {
        // What JSON leaves out is null, whatever the type says.
        if (registration is not { Address.Value: not null, Language: { Length: 2 } language } || registration.DeviceId == Guid.Empty)
            return false;

        var service = registration.Address.Service;
        var fits = service switch
        {
            NotificationPushServices.Google => registration.Platform == NotificationPlatforms.Android,
            NotificationPushServices.Apple => registration.Platform is NotificationPlatforms.iOS or NotificationPlatforms.MacCatalyst,
            NotificationPushServices.Windows => registration.Platform == NotificationPlatforms.Windows,
            NotificationPushServices.Web => registration.Platform == NotificationPlatforms.Web,
            _ => false
        };

        return fits
            && language.All(char.IsAsciiLetter)
            && (registration.Version is null || registration.Version.Length <= NotificationConfiguration.VersionLength)
            && registration.Address.Value.Length <= NotificationDeviceConfiguration.AddressLength
            && channels.Any(channel => channel.Service == service && channel.CanReach(application) && channel.IsValid(registration.Address));
    }
}
