using System.Buffers.Text;
using System.Security.Cryptography;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// The key with which this server identifies itself to browsers (VAPID, RFC 8292).
/// </summary>
/// <param name="Key">The key pair.</param>
internal sealed record WebPushKey(ECDsa Key)
{
    /// <summary>Gets the public key as base64url, as browsers want it.</summary>
    public string PublicKey { get; } = Base64Url.EncodeToString(WebPushEncryption.GetPublicKey(Key.ExportParameters(false)));
}
