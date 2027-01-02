using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Makes the signed tokens with which the server identifies itself to a push service.
/// </summary>
internal static class JsonWebToken
{
    /// <summary>Signs with an elliptic curve key on P-256 (ES256).</summary>
    public static string Create(ECDsa key, JsonObject claims, string? keyId = null) =>
        Create("ES256", keyId, claims, data => key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));

    /// <summary>Signs with an RSA key (RS256).</summary>
    public static string Create(RSA key, JsonObject claims, string? keyId = null) =>
        // This is a signature and encrypts nothing, and Google accepts no other algorithm for a service account than RS256.
#pragma warning disable S5542
        Create("RS256", keyId, claims, data => key.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
#pragma warning restore S5542

    private static string Create(string algorithm, string? keyId, JsonObject claims, Func<byte[], byte[]> sign)
    {
        var header = new JsonObject { ["alg"] = algorithm, ["typ"] = "JWT" };
        if (keyId is not null)
            header["kid"] = keyId;

        var content = $"{Encode(header)}.{Encode(claims)}";
        return $"{content}.{Base64Url.EncodeToString(sign(Encoding.ASCII.GetBytes(content)))}";
    }

    private static string Encode(JsonObject value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            value.WriteTo(writer);

        return Base64Url.EncodeToString(stream.ToArray());
    }
}
