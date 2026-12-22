using System.IO;
using System.Security.Cryptography;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Decides whether a downloaded update file may be launched. It has no platform dependencies; the signature
/// check is passed in by the caller.
/// </summary>
internal static class UpdatePackageVerification
{
    /// <summary>
    /// Fails when no way to verify an update is configured and unverified updates are not explicitly allowed.
    /// </summary>
    public static void EnsureConfigured(byte[]? expectedHash, string? expectedPublisher, bool allowUnverified)
    {
        if (expectedHash is null && string.IsNullOrWhiteSpace(expectedPublisher) && !allowUnverified)
            throw new InvalidOperationException(
                "The update cannot be verified. Configure UpdateOptions.ExpectedSha256 or UpdateOptions.ExpectedPublisher, " +
                "or set UpdateOptions.AllowUnverifiedUpdates to launch updates without verification.");
    }

    /// <summary>
    /// Fails unless the file passes every configured check.
    /// </summary>
    /// <param name="path">The downloaded file.</param>
    /// <param name="expectedHash">The expected SHA-256 digest, or <c>null</c> when none is configured.</param>
    /// <param name="expectedPublisher">The expected signer: its common name or full certificate subject.</param>
    /// <param name="allowUnverified">Whether a file may be launched when no check is configured.</param>
    /// <param name="getTrustedSignerNames">
    /// Returns the names of the signer when the file carries a signature that the system trusts; otherwise <c>null</c>.
    /// </param>
    public static void Verify(
        string path,
        byte[]? expectedHash,
        string? expectedPublisher,
        bool allowUnverified,
        Func<string, IReadOnlyCollection<string>?> getTrustedSignerNames)
    {
        EnsureConfigured(expectedHash, expectedPublisher, allowUnverified);

        if (expectedHash is not null)
            VerifySha256(path, expectedHash);

        if (string.IsNullOrWhiteSpace(expectedPublisher))
            return;

        var signerNames = getTrustedSignerNames(path)
            ?? throw new InvalidOperationException("The downloaded update does not have a trusted signature.");

        if (!signerNames.Contains(expectedPublisher.Trim(), StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("The downloaded update is not signed by the expected publisher.");
    }

    /// <summary>
    /// Fails when the SHA-256 digest of the file differs from the expected one.
    /// </summary>
    public static void VerifySha256(string path, byte[] expectedHash)
    {
        byte[] actualHash;
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            actualHash = SHA256.HashData(stream);

        if (!CryptographicOperations.FixedTimeEquals(actualHash, expectedHash))
            throw new InvalidOperationException("The downloaded update does not match the expected SHA-256 digest.");
    }
}
