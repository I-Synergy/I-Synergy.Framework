using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Serializers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.AspNetCore.Extensions;

/// <summary>
/// Extension methods for JSON serialization configuration
/// </summary>
/// <summary>
/// Extension methods for JSON serialization configuration
/// </summary>
public static class JsonSerializerExtensions
{
    /// <summary>
    /// Applies the default JSON serializer options from <see cref="DefaultJsonSerializers.CreateWeb"/> to the provided JsonSerializerOptions
    /// </summary>
    /// <param name="options">The JsonSerializerOptions to configure</param>
    [RequiresUnreferencedCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; use the JsonSerializerContext overload when trimming.")]
    [RequiresDynamicCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; use the JsonSerializerContext overload when publishing with Native AOT.")]
    public static void ApplyDefaultJsonSerializerOptions(this JsonSerializerOptions options) =>
        CopySettings(options, DefaultJsonSerializers.CreateWeb());

    /// <summary>
    /// Applies the default web JSON serializer settings to the provided JsonSerializerOptions and resolves type
    /// metadata from a source-generated context. Trim- and AOT-safe.
    /// </summary>
    /// <remarks>
    /// Enums are written as strings only when <paramref name="context"/> opts in with
    /// <c>[JsonSourceGenerationOptions(UseStringEnumConverter = true)]</c> (or registers a
    /// <c>JsonStringEnumConverter&lt;TEnum&gt;</c> per enum type). Without the opt-in an enum is written as a number and
    /// reading a string into it throws <see cref="System.Text.Json.JsonException"/>. See
    /// <see cref="DefaultJsonSerializers.WithContext(JsonSerializerContext, bool)"/>.
    /// </remarks>
    /// <param name="options">The JsonSerializerOptions to configure</param>
    /// <param name="context">The source-generated context that resolves type metadata.</param>
    public static void ApplyDefaultJsonSerializerOptions(this JsonSerializerOptions options, JsonSerializerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        CopySettings(options, DefaultJsonSerializers.WithContext(context, web: true));
        options.TypeInfoResolver = context;
    }

    private static void CopySettings(JsonSerializerOptions options, JsonSerializerOptions defaultOptions)
    {
        // Copy all properties and settings from the default options
        options.PropertyNamingPolicy = defaultOptions.PropertyNamingPolicy;
        options.DefaultIgnoreCondition = defaultOptions.DefaultIgnoreCondition;
        options.PropertyNameCaseInsensitive = defaultOptions.PropertyNameCaseInsensitive;
        options.NumberHandling = defaultOptions.NumberHandling;
        options.DictionaryKeyPolicy = defaultOptions.DictionaryKeyPolicy;
        options.WriteIndented = defaultOptions.WriteIndented;
        options.ReadCommentHandling = defaultOptions.ReadCommentHandling;
        options.ReferenceHandler = defaultOptions.ReferenceHandler;

        // Clear existing converters and add all converters from the default options
        options.Converters.Clear();

        foreach (var converter in defaultOptions.Converters.EnsureNotNull())
        {
            options.Converters.Add(converter);
        }
    }

    /// <summary>
    /// Applies the default JSON serializer options to MVC JsonOptions
    /// </summary>
    /// <param name="options">The MVC JsonOptions to configure</param>
    [RequiresUnreferencedCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; use the JsonSerializerContext overload when trimming.")]
    [RequiresDynamicCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; use the JsonSerializerContext overload when publishing with Native AOT.")]
    public static void ApplyDefaultJsonSerializerOptions(this Microsoft.AspNetCore.Mvc.JsonOptions options)
    {
        options.JsonSerializerOptions.ApplyDefaultJsonSerializerOptions();
    }

    /// <summary>
    /// Applies the default JSON serializer options to MVC JsonOptions, resolving type metadata from a source-generated context. Trim- and AOT-safe.
    /// </summary>
    /// <remarks>
    /// Enums are written as strings only when <paramref name="context"/> opts in with
    /// <c>[JsonSourceGenerationOptions(UseStringEnumConverter = true)]</c>. Without it an enum is written as a number.
    /// </remarks>
    /// <param name="options">The MVC JsonOptions to configure</param>
    /// <param name="context">The source-generated context that resolves type metadata.</param>
    public static void ApplyDefaultJsonSerializerOptions(this Microsoft.AspNetCore.Mvc.JsonOptions options, JsonSerializerContext context)
    {
        options.JsonSerializerOptions.ApplyDefaultJsonSerializerOptions(context);
    }

    /// <summary>
    /// Applies the default JSON serializer options to Minimal API JsonOptions
    /// </summary>
    /// <param name="options">The Minimal API JsonOptions to configure</param>
    [RequiresUnreferencedCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; use the JsonSerializerContext overload when trimming.")]
    [RequiresDynamicCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; use the JsonSerializerContext overload when publishing with Native AOT.")]
    public static void ApplyDefaultJsonSerializerOptions(this Microsoft.AspNetCore.Http.Json.JsonOptions options)
    {
        options.SerializerOptions.ApplyDefaultJsonSerializerOptions();
    }

    /// <summary>
    /// Applies the default JSON serializer options to Minimal API JsonOptions, resolving type metadata from a source-generated context. Trim- and AOT-safe.
    /// </summary>
    /// <remarks>
    /// Enums are written as strings only when <paramref name="context"/> opts in with
    /// <c>[JsonSourceGenerationOptions(UseStringEnumConverter = true)]</c>. Without it an enum is written as a number.
    /// </remarks>
    /// <param name="options">The Minimal API JsonOptions to configure</param>
    /// <param name="context">The source-generated context that resolves type metadata.</param>
    public static void ApplyDefaultJsonSerializerOptions(this Microsoft.AspNetCore.Http.Json.JsonOptions options, JsonSerializerContext context)
    {
        options.SerializerOptions.ApplyDefaultJsonSerializerOptions(context);
    }

    /// <summary>
    /// Configures all JSON serialization options in the service collection to use the default settings
    /// </summary>
    /// <param name="services">The service collection to configure</param>
    /// <param name="includeControllers">Include registrations for mvc and controllers</param>
    /// <returns>The service collection for chaining</returns>
    [RequiresUnreferencedCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; use the JsonSerializerContext overload when trimming.")]
    [RequiresDynamicCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; use the JsonSerializerContext overload when publishing with Native AOT.")]
    public static IServiceCollection ConfigureDefaultJsonSerialization(this IServiceCollection services, bool includeControllers = false)
    {
        services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
                options.ApplyDefaultJsonSerializerOptions());

        return services;
    }

    /// <summary>
    /// Configures the Minimal API JSON options to use the default settings and a source-generated context. Trim- and AOT-safe.
    /// </summary>
    /// <remarks>
    /// Enums are written as strings only when <paramref name="context"/> opts in with
    /// <c>[JsonSourceGenerationOptions(UseStringEnumConverter = true)]</c>. Without it an enum is written as a number.
    /// </remarks>
    /// <param name="services">The service collection to configure</param>
    /// <param name="context">The source-generated context that resolves type metadata.</param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection ConfigureDefaultJsonSerialization(this IServiceCollection services, JsonSerializerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
                options.ApplyDefaultJsonSerializerOptions(context));

        return services;
    }

    /// <summary>
    /// Configures all JSON serialization options in the service collection to use the default settings
    /// </summary>
    /// <param name="services">The service collection to configure</param>
    /// <returns>The service collection for chaining</returns>
    [RequiresUnreferencedCode("MVC controllers use reflection to discover and bind controllers and models; not trim-compatible.")]
    [RequiresDynamicCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; not supported under Native AOT.")]
    public static IMvcBuilder AddControllerWithDefaultJsonSerialization(this IServiceCollection services) =>
        AddControllerWithDefaultJsonSerialization(services, null);

    /// <summary>
    /// Configures all JSON serialization options in the service collection to use the default settings
    /// </summary>
    /// <param name="services">The service collection to configure</param>
    /// <param name="configure"></param>
    /// <returns>The service collection for chaining</returns>
    [RequiresUnreferencedCode("MVC controllers use reflection to discover and bind controllers and models; not trim-compatible.")]
    [RequiresDynamicCode("Uses DefaultJsonSerializers.CreateWeb(), which relies on the reflection-based JSON resolver; not supported under Native AOT.")]
    public static IMvcBuilder AddControllerWithDefaultJsonSerialization(this IServiceCollection services, Action<MvcOptions>? configure)
    {
        services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options => options.ApplyDefaultJsonSerializerOptions());

        var mvcBuilder = services.AddControllers(configure)
            .AddJsonOptions(options => options.ApplyDefaultJsonSerializerOptions());

        return mvcBuilder;
    }
}
