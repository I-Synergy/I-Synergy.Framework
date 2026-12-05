using ISynergy.Framework.Globalization.Converters;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.Core.Serializers;

/// <summary>
/// The framework's default <see cref="JsonSerializerOptions"/>.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="CreateDefault"/> and <see cref="CreateWeb"/> carry no <see cref="JsonSerializerOptions.TypeInfoResolver"/>,
/// so they rely on the reflection-based resolver. That works on the JIT, but a trimmed or Native AOT publish disables
/// the reflection resolver and <see cref="JsonSerializer"/> then throws <see cref="InvalidOperationException"/>.
/// </para>
/// <para>
/// Trimmed and AOT-published applications use <see cref="WithContext(JsonSerializerContext, bool)"/> instead. It applies
/// the same settings and resolves metadata from a source-generated <see cref="JsonSerializerContext"/>, so no reflection
/// is required at run time.
/// </para>
/// <para>
/// <b>String enums.</b> <see cref="CreateDefault"/> and <see cref="CreateWeb"/> write enums as strings (they add a
/// <see cref="JsonStringEnumConverter"/>). <see cref="WithContext(JsonSerializerContext, bool)"/> does not: it writes an
/// enum as a number unless the context itself opts in, for example with
/// <c>[JsonSourceGenerationOptions(UseStringEnumConverter = true)]</c> on the context class, or with a
/// <c>JsonStringEnumConverter&lt;TEnum&gt;</c> registered for each enum type. Reading a string value into an enum
/// without the opt-in throws <see cref="JsonException"/>.
/// </para>
/// </remarks>
public static class DefaultJsonSerializers
{
    /// <summary>
    /// Gets the default options. The reflection-based resolver is used, so this is not trim- or AOT-safe.
    /// Use <see cref="WithContext(JsonSerializerContext, bool)"/> when trimming or publishing with Native AOT.
    /// Enums are written as strings.
    /// </summary>
    [RequiresUnreferencedCode("The returned options use the reflection-based resolver; use WithContext when trimming or publishing with Native AOT.")]
    [RequiresDynamicCode("The returned options use the reflection-based resolver; use WithContext when publishing with Native AOT.")]
    public static JsonSerializerOptions CreateDefault()
    {
        var options = CreateOptions(web: false);
        options.Converters.Insert(0, new JsonStringEnumConverter());
        return options;
    }

    /// <summary>
    /// Gets the web options. The reflection-based resolver is used, so this is not trim- or AOT-safe.
    /// Use <see cref="WithContext(JsonSerializerContext, bool)"/> when trimming or publishing with Native AOT.
    /// Enums are written as strings.
    /// </summary>
    [RequiresUnreferencedCode("The returned options use the reflection-based resolver; use WithContext when trimming or publishing with Native AOT.")]
    [RequiresDynamicCode("The returned options use the reflection-based resolver; use WithContext when publishing with Native AOT.")]
    public static JsonSerializerOptions CreateWeb()
    {
        var options = CreateOptions(web: true);
        options.Converters.Insert(0, new JsonStringEnumConverter());
        return options;
    }

    /// <summary>
    /// Gets the default or web options with the metadata resolver of a source-generated context attached.
    /// This overload is trim- and AOT-safe.
    /// </summary>
    /// <remarks>
    /// Enums are not converted to strings by this method. The context must opt in, with
    /// <c>[JsonSourceGenerationOptions(UseStringEnumConverter = true)]</c> on the context class or with a
    /// <c>JsonStringEnumConverter&lt;TEnum&gt;</c> for each enum type. Without the opt-in an enum is written as its
    /// number, and a string value cannot be read into it (<see cref="JsonException"/>). Behaviour change: earlier
    /// versions wrote string enums here without an opt-in.
    /// </remarks>
    /// <param name="context">The source-generated context that resolves type metadata.</param>
    /// <param name="web">When <c>true</c>, returns the web options; otherwise the default options.</param>
    /// <returns>The options with <paramref name="context"/> as their resolver.</returns>
    public static JsonSerializerOptions WithContext(JsonSerializerContext context, bool web = false)
    {
        var options = CreateOptions(web);
        options.TypeInfoResolver = context;
        return options;
    }

    // Builds the settings shared by CreateDefault, CreateWeb and WithContext. It holds no enum converter: the
    // non-generic JsonStringEnumConverter is RequiresDynamicCode, so only the reflection factories add it.
    private static JsonSerializerOptions CreateOptions(bool web) => web
        ? new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            AllowTrailingCommas = true,
            Converters =
            {
                new DateTimeConverter(),
                new DateTimeOffsetConverter(),
                new TimeOnlyConverter()
            },
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            IgnoreReadOnlyFields = true,
            IgnoreReadOnlyProperties = true,
            IncludeFields = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Skip,
            WriteIndented = true,
            ReferenceHandler = null
        }
        : new JsonSerializerOptions(JsonSerializerDefaults.General)
        {
            Converters =
            {
                new DateTimeConverter(),
                new DateTimeOffsetConverter(),
                new TimeOnlyConverter()
            },
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            WriteIndented = true,
            ReferenceHandler = ReferenceHandler.Preserve
        };
}
