using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.AspNetCore.Extensions;

/// <summary>
/// Class HttpContentExtensions.
/// </summary>
public static class HttpContentExtensions
{
    private static readonly JsonSerializerOptions _options = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Reads the HTTP content as an instance of <typeparamref name="T"/> by deserializing the JSON body.
    /// </summary>
    /// <typeparam name="T">The type to deserialize the response content into.</typeparam>
    /// <param name="content">The content.</param>
    /// <returns>The deserialized instance of <typeparamref name="T"/>, or <c>null</c> if deserialization returns no result.</returns>
    [RequiresUnreferencedCode("Uses the reflection-based JSON resolver; use the JsonTypeInfo overload when trimming.")]
    [RequiresDynamicCode("Uses the reflection-based JSON resolver; use the JsonTypeInfo overload when publishing with Native AOT.")]
    public static async Task<T?> ReadAsAsync<T>(this HttpContent content)
    {
        var json = await content.ReadAsStringAsync().ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(json, _options);
    }

    /// <summary>
    /// Reads the HTTP content as an instance of <typeparamref name="T"/> using source-generated metadata. Trim- and AOT-safe.
    /// </summary>
    /// <typeparam name="T">The type to deserialize the response content into.</typeparam>
    /// <param name="content">The content.</param>
    /// <param name="jsonTypeInfo">The source-generated metadata for <typeparamref name="T"/>.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The deserialized instance of <typeparamref name="T"/>, or <c>null</c> if deserialization returns no result.</returns>
    public static async Task<T?> ReadAsAsync<T>(this HttpContent content, JsonTypeInfo<T> jsonTypeInfo, CancellationToken cancellationToken = default)
    {
        var json = await content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize(json, jsonTypeInfo);
    }
}
