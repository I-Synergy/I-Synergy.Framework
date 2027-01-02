namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Keeps the token of a push service until shortly before it expires. Many notifications are sent at the same time; only
/// one of them fetches a new token.
/// </summary>
internal sealed class PushToken(TimeProvider clock, Func<CancellationToken, Task<(string Token, TimeSpan Lifetime)>> create)
{
    /// <summary>How long a refused token is kept at least, so that a wrong key does not lead to a request per device.</summary>
    private static readonly TimeSpan ShortestUse = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _gate = new(1);
    private string? _token;
    private DateTimeOffset _createdAt;
    private DateTimeOffset _expiresAt;

    /// <summary>Gets a valid token.</summary>
    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var now = clock.GetUtcNow();

            if (_token is null || now >= _expiresAt)
            {
                var (token, lifetime) = await create(cancellationToken).ConfigureAwait(false);
                _token = token;
                _createdAt = now;
                _expiresAt = now + lifetime;
            }

            return _token;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Forgets a token that the service refused.</summary>
    /// <returns><see langword="true"/> when trying again makes sense.</returns>
    public bool Refuse()
    {
        if (clock.GetUtcNow() - _createdAt < ShortestUse)
            return false;

        _expiresAt = default;
        return true;
    }
}
