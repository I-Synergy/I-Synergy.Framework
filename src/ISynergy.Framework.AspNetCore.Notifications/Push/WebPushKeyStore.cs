using ISynergy.Framework.AspNetCore.Notifications.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Keeps the key for browsers in the database, encrypted with the data protection of the application.
/// </summary>
/// <typeparam name="TContext">The database context that holds the tables.</typeparam>
internal sealed class WebPushKeyStore<TContext>(
    IServiceScopeFactory scopes,
    IDataProtectionProvider protection,
    TimeProvider clock,
    ILogger<WebPushKeyStore<TContext>> logger) : IWebPushKeyStore, IDisposable
    where TContext : DbContext
{
    private const string Name = "web-push";

    private readonly SemaphoreSlim _gate = new(1);
    private readonly IDataProtector _protector = protection.CreateProtector("ISynergy.Framework.AspNetCore.Notifications.WebPushKey");
    private WebPushKey? _key;

    /// <inheritdoc />
    public void Dispose()
    {
        _key?.Key.Dispose();
        _gate.Dispose();
    }

    /// <inheritdoc />
    public async Task<WebPushKey> GetAsync(CancellationToken cancellationToken)
    {
        if (_key is { } known)
            return known;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return _key ??= await LoadAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<WebPushKey> LoadAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var stored = await context.Set<NotificationKey>().FirstOrDefaultAsync(key => key.Name == Name, cancellationToken).ConfigureAwait(false);

        if (stored is not null && Read(stored.Value) is { } existing)
            return existing;

        var created = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var value = _protector.Protect(Convert.ToBase64String(created.ExportPkcs8PrivateKey()));

        if (stored is null)
            context.Set<NotificationKey>().Add(new NotificationKey { Name = Name, Value = value, CreatedAt = clock.GetUtcNow() });
        else
            (stored.Value, stored.CreatedAt) = (value, clock.GetUtcNow());

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new WebPushKey(created);
        }
        catch (DbUpdateException)
        {
            // Another server was first. Its key counts.
            created.Dispose();
            context.ChangeTracker.Clear();
            var other = await context.Set<NotificationKey>().AsNoTracking().FirstOrDefaultAsync(key => key.Name == Name, cancellationToken).ConfigureAwait(false);

            if (other is null || Read(other.Value) is not { } key)
                throw;

            return key;
        }
    }

    private WebPushKey? Read(string value)
    {
        try
        {
            var key = ECDsa.Create();
            key.ImportPkcs8PrivateKey(Convert.FromBase64String(_protector.Unprotect(value)), out _);
            return new WebPushKey(key);
        }
        catch (CryptographicException exception)
        {
            // The keys of the data protection are gone. Browsers subscribe again with the new key when they open the application.
            logger.LogWarning(exception, "The key for notifications to browsers cannot be decrypted any more; a new one is made");
            return null;
        }
    }
}
