using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Encrypts a message for one browser (RFC 8291 with the content encoding of RFC 8188), so that the push service in between
/// cannot read it.
/// </summary>
internal static class WebPushEncryption
{
    /// <summary>The length of a public key: one byte for the format, and two coordinates.</summary>
    public const int PublicKeyLength = 65;

    /// <summary>The length of the secret that the browser shares with the server.</summary>
    public const int SecretLength = 16;

    private const int SaltLength = 16;
    private const int TagLength = 16;
    private const int RecordSize = 4096;

    /// <summary>Encrypts a message in one record.</summary>
    /// <param name="message">The message.</param>
    /// <param name="browserKey">The public key of the browser.</param>
    /// <param name="secret">The secret of the browser.</param>
    /// <returns>The body of the request.</returns>
    public static byte[] Encrypt(ReadOnlySpan<byte> message, byte[] browserKey, byte[] secret)
    {
        using var key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(message, browserKey, secret, key, RandomNumberGenerator.GetBytes(SaltLength));
    }

    /// <summary>Encrypts with a given key and salt. Only for the example of the standard; both must be new for every message.</summary>
    internal static byte[] Encrypt(ReadOnlySpan<byte> message, byte[] browserKey, byte[] secret, ECDiffieHellman key, byte[] salt)
    {
        var serverKey = GetPublicKey(key.ExportParameters(false));
        using var browser = ECDiffieHellman.Create(CreateParameters(browserKey));

        var shared = key.DeriveRawSecretAgreement(browser.PublicKey);
        var keyMaterial = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, secret, [.. "WebPush: info\0"u8, .. browserKey, .. serverKey]);
        var contentKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, keyMaterial, 16, salt, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, keyMaterial, 12, salt, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));

        // The last record ends with the byte 2.
        byte[] content = [.. message, 2];

        var result = new byte[SaltLength + 4 + 1 + serverKey.Length + content.Length + TagLength];
        salt.CopyTo(result, 0);
        BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(SaltLength), RecordSize);
        result[SaltLength + 4] = (byte)serverKey.Length;
        serverKey.CopyTo(result, SaltLength + 5);

        var encrypted = result.AsSpan(SaltLength + 5 + serverKey.Length);
        using var cipher = new AesGcm(contentKey, TagLength);
        cipher.Encrypt(nonce, content, encrypted[..content.Length], encrypted[content.Length..]);

        return result;
    }

    /// <summary>Writes a public key as one byte for the format and the two coordinates.</summary>
    public static byte[] GetPublicKey(ECParameters parameters) => [4, .. parameters.Q.X!, .. parameters.Q.Y!];

    /// <summary>Determines whether bytes are a public key on the curve.</summary>
    public static bool IsPublicKey(byte[] value)
    {
        if (value.Length != PublicKeyLength || value[0] != 4)
            return false;

        try
        {
            using var key = ECDiffieHellman.Create(CreateParameters(value));
            return true;
        }
        catch (Exception exception) when (exception is CryptographicException or PlatformNotSupportedException)
        {
            // Windows reports a point that is not on the curve as a curve that it does not support.
            return false;
        }
    }

    private static ECParameters CreateParameters(byte[] publicKey) => new()
    {
        Curve = ECCurve.NamedCurves.nistP256,
        Q = new ECPoint { X = publicKey[1..33], Y = publicKey[33..65] }
    };
}
