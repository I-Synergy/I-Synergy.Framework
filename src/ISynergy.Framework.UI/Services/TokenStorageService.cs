using Microsoft.Extensions.Logging;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Helpers;
using ISynergy.Framework.Core.Abstractions.Services;
using System.Globalization;

#if WINDOWS
using Windows.Security.Credentials;
#elif ANDROID
using System.Text;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
#elif IOS || MACCATALYST
using Foundation;
using Security;
#endif

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Platform-specific secure token storage implementation.
/// </summary>
/// <remarks>
/// <para>
/// Where the tokens live depends on the platform:
/// </para>
/// <list type="bullet">
/// <item><description>Windows: the Windows credential store (<c>PasswordVault</c>).</description></item>
/// <item><description>Android: the app's private <c>SharedPreferences</c>. Every value is encrypted with an AES-256-GCM
/// key held in the Android Keystore before it is written, and the stored form is <c>v1:</c> followed by Base64 of
/// <c>IV || ciphertext || tag</c>. Keystore keys cannot be exported, so the preference file alone is not enough to
/// recover a token. Legacy plaintext entries are read once, returned, and overwritten with the encrypted form.
/// Entries that cannot be decrypted (for example after the Keystore key was lost in a restore) are cleared and
/// reported as absent.</description></item>
/// <item><description>iOS and Mac Catalyst: the Keychain, as a generic password item with
/// <c>AfterFirstUnlockThisDeviceOnly</c> accessibility. Items are not synchronised to iCloud or restored to another device.</description></item>
/// <item><description>Other platforms: no secure store is available. Reads return <c>null</c> and writes are discarded;
/// a warning is logged once per instance.</description></item>
/// </list>
/// <para>
/// <b>Backup (Android).</b> The preference file is written to the app's private storage, which Android backs up by default
/// when <c>android:allowBackup</c> is <c>true</c> (the default). An <c>adb backup</c> or a cloud backup then contains the
/// encrypted values, but not the Keystore key, so they cannot be decrypted on the restored device. Consuming apps should still
/// set <c>android:allowBackup="false"</c> on the <c>application</c> element, or exclude the preference file from backup with
/// <c>dataExtractionRules</c> (Android 12+) or <c>fullBackupContent</c> (older versions), so that tokens are not copied off the device at all.
/// </para>
/// </remarks>
public class TokenStorageService : ITokenStorageService
{
#if WINDOWS || ANDROID || IOS || MACCATALYST
    private readonly IInfoService _infoService;
#endif
    private readonly ILogger<TokenStorageService> _logger;

#if !(WINDOWS || ANDROID || IOS || MACCATALYST)
    private int _unsupportedPlatformWarned;
#endif

    private const string AccessTokenKey = "access_token";
    private const string RefreshTokenKey = "refresh_token";
    private const string IdTokenKey = "id_token";
    private const string TokenExpiryKey = "token_expiry";
    private const string EnvironmentKey = "environment";

    /// <summary>
    /// Initializes a new instance of the <see cref="TokenStorageService"/> class.
    /// </summary>
    /// <param name="logger">The logger. Token values are never written to it.</param>
    /// <remarks>
    /// On Windows, Android, iOS and Mac Catalyst the service also takes an <c>IInfoService</c> whose product name
    /// names the credential store entry or preference file. Other platforms have no secure store and do not need it.
    /// </remarks>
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

    /// <inheritdoc />
    public Task<string?> GetAccessTokenAsync() =>
        GetSecureValueAsync(AccessTokenKey);

    /// <inheritdoc />
    public Task<string?> GetRefreshTokenAsync() =>
        GetSecureValueAsync(RefreshTokenKey);

    /// <inheritdoc />
    public Task<string?> GetIdTokenAsync() =>
        GetSecureValueAsync(IdTokenKey);

    /// <inheritdoc />
    public async Task<DateTimeOffset?> GetTokenExpiryAsync()
    {
        var expiryString = await GetSecureValueAsync(TokenExpiryKey);
        if (string.IsNullOrEmpty(expiryString))
            return null;

        if (DateTimeOffset.TryParse(expiryString, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiry))
            return expiry;

        return null;
    }

    /// <inheritdoc />
    public async Task<string?> GetEnvironmentAsync()
    {
        var environmentString = await GetSecureValueAsync(EnvironmentKey);

        if (string.IsNullOrEmpty(environmentString))
            return null;

        return environmentString;
    }

    /// <inheritdoc />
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

    /// <inheritdoc />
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
        return Task.FromResult(ReadAndroidValue(key));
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
        WarnSecureStorageUnavailableOnce();
        _ = key;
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
        // Encryption failures propagate to SaveTokensAsync, which logs them once through its exception filter.
        var encrypted = EncryptForStorage(value);
        var preferences = GetAndroidPreferences();
        var editor = preferences?.Edit();
        editor?.PutString(key, encrypted);
        editor?.Apply();
#elif IOS || MACCATALYST
        // Remove + Add is the update path: the re-added item carries the same accessibility class. The removal
        // matches on service and account only, so that it finds the stored item whatever its value is.
        using (var existing = CreateKeychainQuery(key))
            SecKeyChain.Remove(existing);

        using var record = CreateKeychainQuery(key);
        record.ValueData = NSData.FromString(value);
        record.Accessible = SecAccessible.AfterFirstUnlockThisDeviceOnly;

        var status = SecKeyChain.Add(record);
        if (status == SecStatusCode.DuplicateItem)
        {
            using var query = CreateKeychainQuery(key);
            using var changes = new SecRecord
            {
                ValueData = NSData.FromString(value),
                Accessible = SecAccessible.AfterFirstUnlockThisDeviceOnly
            };
            status = SecKeyChain.Update(query, changes);
        }

        // Failures propagate to SaveTokensAsync, which logs them once through its exception filter.
        if (status != SecStatusCode.Success)
            throw new InvalidOperationException($"The keychain did not store the value for key '{key}': {status}.");
#else
        WarnSecureStorageUnavailableOnce();
        _ = key;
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
        var preferences = GetAndroidPreferences();
        var editor = preferences?.Edit();
        editor?.Remove(key);
        editor?.Apply();
#elif IOS || MACCATALYST
        using var query = CreateKeychainQuery(key);
        SecKeyChain.Remove(query);
#else
        WarnSecureStorageUnavailableOnce();
        _ = key;
#endif
        return Task.CompletedTask;
    }

#if !(WINDOWS || ANDROID || IOS || MACCATALYST)
    /// <summary>
    /// Logs, once per instance, that no secure store exists on this platform. Values are not stored.
    /// </summary>
    private void WarnSecureStorageUnavailableOnce()
    {
        if (System.Threading.Interlocked.Exchange(ref _unsupportedPlatformWarned, 1) == 0)
        {
            _logger.LogWarning("Secure token storage is not available on this platform. Tokens are not persisted and do not survive a restart.");
        }
    }
#endif

#if IOS || MACCATALYST
    private SecRecord CreateKeychainQuery(string key) => new(SecKind.GenericPassword)
    {
        Service = _infoService.ProductName,
        Account = key
    };
#endif

#if ANDROID
    private const string AndroidKeyAlias = "ISynergy.Framework.UI.TokenStorage.AesGcm.v1";
    private const string AndroidKeyStoreProvider = "AndroidKeyStore";
    private const string AesGcmTransformation = "AES/GCM/NoPadding";
    private const int GcmTagBits = 128;
    private const int MinimumKeystoreApiLevel = 23;

    private Android.Content.ISharedPreferences? GetAndroidPreferences() =>
        Android.App.Application.Context.GetSharedPreferences(_infoService.ProductName, Android.Content.FileCreationMode.Private);

    /// <summary>
    /// Reads a value from preferences. Encrypted values are decrypted; undecryptable values are cleared and reported as
    /// absent; legacy plaintext is returned and overwritten with its encrypted form. Never throws.
    /// </summary>
    private string? ReadAndroidValue(string key)
    {
        string? stored;
        try
        {
            stored = GetAndroidPreferences()?.GetString(key, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read token preferences for key {Key}", key);
            return null;
        }

        if (stored is null)
            return null;

        if (SecureValueEnvelope.IsEnvelope(stored))
        {
            var plainText = TryDecryptFromStorage(stored);
            if (plainText is null)
            {
                _logger.LogWarning("Stored token for key {Key} could not be decrypted and was cleared; the user must sign in again", key);
                RemoveAndroidEntry(key);
            }

            return plainText;
        }

        // Legacy plaintext written before encryption existed: return it once, then replace it with the encrypted form.
        MigrateLegacyPlaintext(key, stored);
        return stored;
    }

    /// <summary>
    /// Overwrites a legacy plaintext entry with its encrypted form. If encryption or the write fails, the plaintext entry
    /// is removed rather than left on disk; the value already read is still returned to the caller.
    /// </summary>
    private void MigrateLegacyPlaintext(string key, string plainText)
    {
        try
        {
            var encrypted = EncryptForStorage(plainText);
            var editor = GetAndroidPreferences()?.Edit()
                ?? throw new InvalidOperationException("Token preferences are not available.");
            editor.PutString(key, encrypted);
            if (!editor.Commit())
                throw new InvalidOperationException("Encrypted token could not be committed to preferences.");

            _logger.LogDebug("Migrated legacy token entry for key {Key} to encrypted storage", key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not encrypt legacy token entry for key {Key}; the plaintext entry was removed", key);
            RemoveAndroidEntry(key);
        }
    }

    private void RemoveAndroidEntry(string key)
    {
        try
        {
            var editor = GetAndroidPreferences()?.Edit();
            editor?.Remove(key);
            editor?.Commit();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not remove token entry for key {Key}", key);
        }
    }

    /// <summary>
    /// Encrypts a value with the Keystore AES-256-GCM key and frames it with <see cref="SecureValueEnvelope"/>.
    /// </summary>
    private static string EncryptForStorage(string plainText)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(MinimumKeystoreApiLevel))
            throw new NotSupportedException("Encrypted token storage requires Android API 23 or later.");

        var key = GetOrCreateKey();
        using var cipher = Cipher.GetInstance(AesGcmTransformation)
            ?? throw new InvalidOperationException("AES/GCM cipher is not available.");
        // The Keystore generates a random 12-byte IV for each encryption when none is supplied.
        cipher.Init(CipherMode.EncryptMode, key);
        var cipherTextWithTag = cipher.DoFinal(System.Text.Encoding.UTF8.GetBytes(plainText))
            ?? throw new InvalidOperationException("Encryption produced no output.");
        var iv = cipher.GetIV()
            ?? throw new InvalidOperationException("Encryption produced no IV.");

        return SecureValueEnvelope.Seal(iv, cipherTextWithTag);
    }

    /// <summary>
    /// Decrypts an envelope. Returns <c>null</c> for any malformed value, missing key, or authentication failure.
    /// Exception messages are not logged here because they can echo stored data.
    /// </summary>
    private static string? TryDecryptFromStorage(string stored)
    {
        if (!SecureValueEnvelope.TryOpen(stored, out var iv, out var cipherTextWithTag))
            return null;

        try
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(MinimumKeystoreApiLevel))
                return null;

            var key = GetExistingKey();
            if (key is null)
                return null;

            using var cipher = Cipher.GetInstance(AesGcmTransformation);
            if (cipher is null)
                return null;

            cipher.Init(CipherMode.DecryptMode, key, new GCMParameterSpec(GcmTagBits, iv));
            var plainBytes = cipher.DoFinal(cipherTextWithTag);
            return plainBytes is null ? null : System.Text.Encoding.UTF8.GetString(plainBytes);
        }
        catch (Exception)
        {
            // AEADBadTagException, KeyStoreException, UnrecoverableKeyException and similar: treat as "no token".
            return null;
        }
    }

    private static ISecretKey? GetExistingKey()
    {
        using var keyStore = KeyStore.GetInstance(AndroidKeyStoreProvider);
        keyStore?.Load(null, null);
        if (keyStore is null || !keyStore.ContainsAlias(AndroidKeyAlias))
            return null;

        return keyStore.GetKey(AndroidKeyAlias, null) as ISecretKey;
    }

    /// <summary>
    /// Returns the AES-256 key from the Android Keystore, creating it on first use. Keystore keys are not exportable:
    /// <c>getEncoded()</c> returns <c>null</c>, so the key material never reaches the app's memory or storage.
    /// </summary>
    private static ISecretKey GetOrCreateKey()
    {
        var existing = GetExistingKey();
        if (existing is not null)
            return existing;

        using var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, AndroidKeyStoreProvider)
            ?? throw new InvalidOperationException("AES key generator is not available in the Android Keystore.");

        var spec = new KeyGenParameterSpec.Builder(
                AndroidKeyAlias,
                KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)
            .SetKeySize(256)
            .SetRandomizedEncryptionRequired(true)
            .Build();

        generator.Init(spec);
        var generated = generator.GenerateKey();
        return generated as ISecretKey
            ?? throw new InvalidOperationException("Generated Keystore key is not a secret key.");
    }
#endif
}
