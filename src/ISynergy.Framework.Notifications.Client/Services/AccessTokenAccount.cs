using System.Buffers.Text;
using System.Text.Json;

namespace ISynergy.Framework.Notifications.Client.Services;

/// <summary>
/// Tells from an access token which account it belongs to, only to notice that another account signed in. Nothing is
/// decided on it: the server judges the token.
/// </summary>
internal static class AccessTokenAccount
{
    private const string SignedIn = "signed-in";

    /// <summary>
    /// Reads the subject of a token.
    /// </summary>
    /// <param name="accessToken">The token, or <see langword="null"/> when nobody is signed in.</param>
    /// <returns>The subject, a fixed text for a token that cannot be read, or <see langword="null"/> without a token.</returns>
    public static string? Read(string? accessToken)
    {
        if (accessToken is null)
            return null;

        if (accessToken.Split('.') is not [_, { Length: > 0 } payload, _])
            return SignedIn;

        try
        {
            using var document = JsonDocument.Parse(Base64Url.DecodeFromChars(payload));

            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("sub", out var subject)
                && subject.ValueKind == JsonValueKind.String
                    ? subject.GetString()
                    : SignedIn;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return SignedIn;
        }
    }
}
