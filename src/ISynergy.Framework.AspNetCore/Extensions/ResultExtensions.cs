using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Models.Results;
using ISynergy.Framework.Core.Serializers;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.AspNetCore.Extensions;

/// <summary>
/// Extension methods for converting <see cref="HttpResponseMessage"/> content to Result types.
/// </summary>
public static class ResultExtensions
{
    /// <summary>
    /// Deserializes the response content as a <see cref="Result{T}"/>.
    /// </summary>
    /// <typeparam name="T">The result value type.</typeparam>
    /// <param name="response">The HTTP response message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="IResult{T}"/> deserialized from the response body, or <c>null</c> if deserialization fails.</returns>
    [RequiresUnreferencedCode("Uses the reflection-based JSON resolver; use the JsonTypeInfo overload when trimming.")]
    [RequiresDynamicCode("Uses the reflection-based JSON resolver; use the JsonTypeInfo overload when publishing with Native AOT.")]
    public static async Task<IResult<T>?> ToResult<T>(this HttpResponseMessage response, CancellationToken cancellationToken = default)
    {
        var responseAsString = await response.Content.ReadAsStringAsync(cancellationToken);
        var responseObject = JsonSerializer.Deserialize<Result<T>>(responseAsString, DefaultJsonSerializers.CreateWeb());
        return responseObject;
    }

    /// <summary>
    /// Deserializes the response content as a <see cref="Result"/>.
    /// </summary>
    /// <param name="response">The HTTP response message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="IResult"/> deserialized from the response body, or <c>null</c> if deserialization fails.</returns>
    [RequiresUnreferencedCode("Uses the reflection-based JSON resolver; use the JsonTypeInfo overload when trimming.")]
    [RequiresDynamicCode("Uses the reflection-based JSON resolver; use the JsonTypeInfo overload when publishing with Native AOT.")]
    public static async Task<IResult?> ToResult(this HttpResponseMessage response, CancellationToken cancellationToken = default)
    {
        var responseAsString = await response.Content.ReadAsStringAsync(cancellationToken);
        var responseObject = JsonSerializer.Deserialize<Result>(responseAsString, DefaultJsonSerializers.CreateWeb());
        return responseObject;
    }

    /// <summary>
    /// Deserializes the response content as a <see cref="Result{T}"/> using source-generated metadata. Trim- and AOT-safe.
    /// </summary>
    /// <typeparam name="T">The result value type.</typeparam>
    /// <param name="response">The HTTP response message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="jsonTypeInfo">The source-generated metadata for <see cref="Result{T}"/>.</param>
    /// <returns>A <see cref="IResult{T}"/> deserialized from the response body, or <c>null</c> if deserialization fails.</returns>
    public static async Task<IResult<T>?> ToResult<T>(this HttpResponseMessage response, JsonTypeInfo<Result<T>> jsonTypeInfo, CancellationToken cancellationToken = default)
    {
        var responseAsString = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize(responseAsString, jsonTypeInfo);
    }

    /// <summary>
    /// Deserializes the response content as a <see cref="Result"/> using source-generated metadata. Trim- and AOT-safe.
    /// </summary>
    /// <param name="response">The HTTP response message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="jsonTypeInfo">The source-generated metadata for <see cref="Result"/>.</param>
    /// <returns>A <see cref="IResult"/> deserialized from the response body, or <c>null</c> if deserialization fails.</returns>
    public static async Task<IResult?> ToResult(this HttpResponseMessage response, JsonTypeInfo<Result> jsonTypeInfo, CancellationToken cancellationToken = default)
    {
        var responseAsString = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize(responseAsString, jsonTypeInfo);
    }

    /// <summary>
    /// Deserializes the response content as a <see cref="PaginatedResult{T}"/>.
    /// </summary>
    /// <typeparam name="T">The result item type.</typeparam>
    /// <param name="response">The HTTP response message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="PaginatedResult{T}"/> deserialized from the response body, or <c>null</c> if deserialization fails.</returns>
    [RequiresUnreferencedCode("Uses the reflection-based JSON resolver; use the JsonTypeInfo overload when trimming.")]
    [RequiresDynamicCode("Uses the reflection-based JSON resolver; use the JsonTypeInfo overload when publishing with Native AOT.")]
    public static async Task<PaginatedResult<T>?> ToPaginatedResult<T>(this HttpResponseMessage response, CancellationToken cancellationToken = default)
    {
        var responseAsString = await response.Content.ReadAsStringAsync(cancellationToken);
        var responseObject = JsonSerializer.Deserialize<PaginatedResult<T>>(responseAsString, DefaultJsonSerializers.CreateWeb());
        return responseObject;
    }

    /// <summary>
    /// Deserializes the response content as a <see cref="PaginatedResult{T}"/> using source-generated metadata. Trim- and AOT-safe.
    /// </summary>
    /// <typeparam name="T">The result item type.</typeparam>
    /// <param name="response">The HTTP response message.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="jsonTypeInfo">The source-generated metadata for <see cref="PaginatedResult{T}"/>.</param>
    /// <returns>A <see cref="PaginatedResult{T}"/> deserialized from the response body, or <c>null</c> if deserialization fails.</returns>
    public static async Task<PaginatedResult<T>?> ToPaginatedResult<T>(this HttpResponseMessage response, JsonTypeInfo<PaginatedResult<T>> jsonTypeInfo, CancellationToken cancellationToken = default)
    {
        var responseAsString = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize(responseAsString, jsonTypeInfo);
    }
}
