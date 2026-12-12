using Microsoft.Extensions.Logging;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.Core.Abstractions.Services;
using System.Globalization;

#if WINDOWS
using Windows.Security.Credentials;
#elif ANDROID
using Android.Security.Keystore;
#elif IOS || MACCATALYST
using Foundation;
using Security;
#endif

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Platform-specific secure token storage implementation
/// </summary>
public class TokenStorageService : ITokenStorageService
{
#if WINDOWS || ANDROID || IOS || MACCATALYST
    private readonly IInfoService _infoService;
#endif
    private readonly ILogger<TokenStorageService> _logger;

    private const string AccessTokenKey = "access_token";
    private const string RefreshTokenKey = "refresh_token";
    private const string IdTokenKey = "id_token";
    private const string TokenExpiryKey = "token_expiry";
    private const string EnvironmentKey = "environment";

    public TokenStorageService(
#if WINDOWS || ANDROID || IOS || MACCATALYST
        IInfoService infoService,
#endif
        ILogger<TokenStorageService> logger)
    {
#if WINDOWS || ANDROID || IOS || MACCATALYST
        _infoService = infoService;
#endif
        _logger = logger;
    }

    public Task<string?> GetAccessTokenAsync() =>
        GetSecureValueAsync(AccessTokenKey);

    public Task<string?> GetRefreshTokenAsync() =>
        GetSecureValueAsync(RefreshTokenKey);

    public Task<string?> GetIdTokenAsync() =>
        GetSecureValueAsync(IdTokenKey);

    public async Task<DateTimeOffset?> GetTokenExpiryAsync()
    {
        var expiryString = await GetSecureValueAsync(TokenExpiryKey);
        if (string.IsNullOrEmpty(expiryString))
            return null;

        if (DateTimeOffset.TryParse(expiryString, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiry))
            return expiry;

        return null;
    }

    public async Task<string?> GetEnvironmentAsync()
    {
        var environmentString = await GetSecureValueAsync(EnvironmentKey);

        if (string.IsNullOrEmpty(environmentString))
            return null;

        return environmentString;
    }

    public async Task SaveTokensAsync(string? accessToken, string? refreshToken, string? idToken, DateTimeOffset? expiry, string environment)
    {
        try
        {
            if (!string.IsNullOrEmpty(accessToken))
                await SetSecureValueAsync(AccessTokenKey, accessToken);

            if (!string.IsNullOrEmpty(refreshToken))
                await SetSecureValueAsync(RefreshTokenKey, refreshToken);

            if (!string.IsNullOrEmpty(idToken))
                await SetSecureValueAsync(IdTokenKey, idToken);

            if (expiry.HasValue)
                await SetSecureValueAsync(TokenExpiryKey, expiry.Value.ToString("O"));

            if (!string.IsNullOrEmpty(environment))
                await SetSecureValueAsync(EnvironmentKey, environment);


            _logger.LogDebug("Tokens saved successfully");
        }
        catch (Exception ex) when (LogSaveTokensFailure(ex))
        {
            throw;
        }
    }

    public async Task ClearTokensAsync()
    {
        try
        {
            await DeleteSecureValueAsync(AccessTokenKey);
            await DeleteSecureValueAsync(RefreshTokenKey);
            await DeleteSecureValueAsync(IdTokenKey);
            await DeleteSecureValueAsync(TokenExpiryKey);
            await DeleteSecureValueAsync(EnvironmentKey);

            _logger.LogDebug("Tokens cleared successfully");
        }
        catch (Exception ex) when (LogClearTokensFailure(ex))
        {
            throw;
        }
    }

    /// <summary>
    /// Logs a save-tokens failure and returns <c>false</c> so the original exception keeps
    /// propagating unchanged (exception-filter logging pattern that satisfies S2139).
    /// </summary>
    private bool LogSaveTokensFailure(Exception ex)
    {
        _logger.LogError(ex, "Failed to save tokens");
        return false;
    }

    /// <summary>
    /// Logs a clear-tokens failure and returns <c>false</c> so the original exception keeps
    /// propagating unchanged (exception-filter logging pattern that satisfies S2139).
    /// </summary>
    private bool LogClearTokensFailure(Exception ex)
    {
        _logger.LogError(ex, "Failed to clear tokens");
        return false;
    }

    private Task<string?> GetSecureValueAsync(string key)
    {
#if WINDOWS
        try
        {
            var vault = new PasswordVault();
            var credential = vault.Retrieve(_infoService.ProductName, key);
            credential.RetrievePassword();
            return Task.FromResult<string?>(credential.Password);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Credential not found in PasswordVault for key: {Key}", key);
            return Task.FromResult<string?>(null);
        }
#elif ANDROID
        var preferences = Android.App.Application.Context.GetSharedPreferences(_infoService.ProductName, Android.Content.FileCreationMode.Private);
        return Task.FromResult<string?>(preferences?.GetString(key, null));
#elif IOS || MACCATALYST
        var record = new SecRecord(SecKind.GenericPassword)
        {
            Service = _infoService.ProductName,
            Account = key
        };
        
        // FIX: Use NSString instead of ToString()
        var data = SecKeyChain.QueryAsData(record, true, out var resultCode);
        if (resultCode == SecStatusCode.Success && data != null)
        {
            return Task.FromResult<string?>(NSString.FromData(data, NSStringEncoding.UTF8));
        }
        return Task.FromResult<string?>(null);
#else
        _logger.LogTrace("Secure storage is not available on this platform; no value was read for key {Key}", key);
        return Task.FromResult<string?>(null);
#endif
    }

    private Task SetSecureValueAsync(string key, string value)
    {
#if WINDOWS
        // Failures propagate to SaveTokensAsync, which logs them once through its exception filter.
        var vault = new PasswordVault();
        try
        {
            var oldCredential = vault.Retrieve(_infoService.ProductName, key);
            vault.Remove(oldCredential);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "No existing credential to remove for key: {Key}", key);
        }

        vault.Add(new PasswordCredential(_infoService.ProductName, key, value));
#elif ANDROID
        var preferences = Android.App.Application.Context.GetSharedPreferences(_infoService.ProductName, Android.Content.FileCreationMode.Private);
        var editor = preferences?.Edit();
        editor?.PutString(key, value);
        editor?.Apply();
#elif IOS || MACCATALYST
        var record = new SecRecord(SecKind.GenericPassword)
        {
            Service = _infoService.ProductName,
            Account = key,
            ValueData = NSData.FromString(value)
        };
        
        SecKeyChain.Remove(record);
        SecKeyChain.Add(record);
#else
        _logger.LogTrace("Secure storage is not available on this platform; value for key {Key} was not stored", key);
        _ = value;
#endif
        return Task.CompletedTask;
    }

    private Task DeleteSecureValueAsync(string key)
    {
#if WINDOWS
        try
        {
            var vault = new PasswordVault();
            var credential = vault.Retrieve(_infoService.ProductName, key);
            vault.Remove(credential);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Credential not found for deletion, key: {Key}", key);
        }
#elif ANDROID
        var preferences = Android.App.Application.Context.GetSharedPreferences(_infoService.ProductName, Android.Content.FileCreationMode.Private);
        var editor = preferences?.Edit();
        editor?.Remove(key);
        editor?.Apply();
#elif IOS || MACCATALYST
        var record = new SecRecord(SecKind.GenericPassword)
        {
            Service = _infoService.ProductName,
            Account = key
        };
        SecKeyChain.Remove(record);
#else
        _logger.LogTrace("Secure storage is not available on this platform; no value was deleted for key {Key}", key);
#endif
        return Task.CompletedTask;
    }
}
