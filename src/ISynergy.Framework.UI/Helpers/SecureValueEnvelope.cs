namespace ISynergy.Framework.UI.Helpers;

/// <summary>
/// Platform-independent storage format for values encrypted with an AES-256-GCM key.
/// </summary>
/// <remarks>
/// <para>
/// Encrypted values are stored as <c>v1:</c> followed by the standard Base64 encoding of
/// <c>IV (12 bytes) || ciphertext || GCM tag (16 bytes)</c>. The version prefix lets a reader tell an
/// encrypted value apart from a legacy plaintext value written before encryption existed, and gives a
/// future format a way to coexist with this one.
/// </para>
/// <para>
/// This type holds no key material and performs no cryptography. The platform code that owns the key
/// (for example the Android Keystore) produces the IV and ciphertext and uses this type only to frame
/// and parse them.
/// </para>
/// </remarks>
internal static class SecureValueEnvelope
{
    /// <summary>
    /// Version prefix written in front of every encrypted value.
    /// </summary>
    internal const string Prefix = "v1:";

    /// <summary>
    /// Length in bytes of the GCM initialization vector (nonce).
    /// </summary>
    internal const int IvLength = 12;

    /// <summary>
    /// Length in bytes of the GCM authentication tag appended to the ciphertext.
    /// </summary>
    internal const int TagLength = 16;

    /// <summary>
    /// Determines whether a stored value is in the encrypted envelope format.
    /// </summary>
    /// <param name="storedValue">The raw value read from storage.</param>
    /// <returns><c>true</c> when the value carries the envelope prefix; otherwise <c>false</c> (legacy plaintext).</returns>
    internal static bool IsEnvelope(string storedValue) =>
        storedValue.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>
    /// Frames an IV and ciphertext (with the appended GCM tag) into the stored string format.
    /// </summary>
    /// <param name="iv">The 12-byte IV used for encryption.</param>
    /// <param name="cipherTextWithTag">The ciphertext with the 16-byte GCM tag appended.</param>
    /// <returns>The value to store, beginning with <see cref="Prefix"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when the IV or the tag-bearing ciphertext has an invalid length.</exception>
    internal static string Seal(byte[] iv, byte[] cipherTextWithTag)
    {
        ArgumentNullException.ThrowIfNull(iv);
        ArgumentNullException.ThrowIfNull(cipherTextWithTag);

        if (iv.Length != IvLength)
            throw new ArgumentException($"IV must be {IvLength} bytes.", nameof(iv));

        if (cipherTextWithTag.Length < TagLength)
            throw new ArgumentException($"Ciphertext must contain at least the {TagLength}-byte GCM tag.", nameof(cipherTextWithTag));

        var payload = new byte[IvLength + cipherTextWithTag.Length];
        Buffer.BlockCopy(iv, 0, payload, 0, IvLength);
        Buffer.BlockCopy(cipherTextWithTag, 0, payload, IvLength, cipherTextWithTag.Length);

        return Prefix + Convert.ToBase64String(payload);
    }

    /// <summary>
    /// Parses a stored envelope into its IV and ciphertext (with the appended GCM tag).
    /// </summary>
    /// <param name="storedValue">The raw value read from storage.</param>
    /// <param name="iv">When this method returns <c>true</c>, the 12-byte IV.</param>
    /// <param name="cipherTextWithTag">When this method returns <c>true</c>, the ciphertext with the GCM tag appended.</param>
    /// <returns>
    /// <c>true</c> when the value is a well-formed envelope; <c>false</c> when it is legacy plaintext,
    /// is not valid Base64, or is too short to hold an IV and a tag.
    /// </returns>
    internal static bool TryOpen(string storedValue, out byte[] iv, out byte[] cipherTextWithTag)
    {
        iv = [];
        cipherTextWithTag = [];

        if (!IsEnvelope(storedValue))
            return false;

        var encoded = storedValue.AsSpan(Prefix.Length);
        var buffer = new byte[(encoded.Length / 4 * 3) + 3];
        if (!Convert.TryFromBase64Chars(encoded, buffer, out var written))
            return false;

        if (written < IvLength + TagLength)
            return false;

        iv = buffer.AsSpan(0, IvLength).ToArray();
        cipherTextWithTag = buffer.AsSpan(IvLength, written - IvLength).ToArray();
        return true;
    }
}
