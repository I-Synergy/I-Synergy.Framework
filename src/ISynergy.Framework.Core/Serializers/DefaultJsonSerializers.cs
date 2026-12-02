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
/// </remarks>
public static class DefaultJsonSerializers
{
    // JsonStringEnumConverter is marked RequiresDynamicCode because it builds a JsonStringEnumConverter<TEnum>
    // per enum type. Enum serialization needs no runtime type factory, and the enum types an application
    // serializes are part of its own type graph, so the converter is safe under trimming and AOT.
    [UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode",
        Justification = "JsonStringEnumConverter serializes enums without runtime type generation; the enum types are part of the application's type graph.")]
    private static JsonStringEnumConverter CreateEnumConverter() => new();

    /// <summary>
    /// Gets the default options. The reflection-based resolver is used, so this is not trim- or AOT-safe.
    /// Use <see cref="WithContext(JsonSerializerContext, bool)"/> when trimming or publishing with Native AOT.
    /// </summary>
    [RequiresUnreferencedCode("The returned options use the reflection-based resolver; use WithContext when trimming or publishing with Native AOT.")]
    [RequiresDynamicCode("The returned options use the reflection-based resolver; use WithContext when publishing with Native AOT.")]
    public static JsonSerializerOptions CreateDefault() => CreateOptions(web: false);

    /// <summary>
    /// Gets the web options. The reflection-based resolver is used, so this is not trim- or AOT-safe.
    /// Use <see cref="WithContext(JsonSerializerContext, bool)"/> when trimming or publishing with Native AOT.
    /// </summary>
    [RequiresUnreferencedCode("The returned options use the reflection-based resolver; use WithContext when trimming or publishing with Native AOT.")]
    [RequiresDynamicCode("The returned options use the reflection-based resolver; use WithContext when publishing with Native AOT.")]
    public static JsonSerializerOptions CreateWeb() => CreateOptions(web: true);

    /// <summary>
    /// Gets the default or web options with the metadata resolver of a source-generated context attached.
    /// This overload is trim- and AOT-safe.
    /// </summary>
    /// <param name="context">The source-generated context that resolves type metadata.</param>
    /// <param name="web">When <c>true</c>, returns the web options; otherwise the default options.</param>
    /// <returns>The options with <paramref name="context"/> as their resolver.</returns>
    public static JsonSerializerOptions WithContext(JsonSerializerContext context, bool web = false)
    {
        var options = CreateOptions(web);
        options.TypeInfoResolver = context;
        return options;
    }

    // Builds the settings for both CreateDefault and CreateWeb. Kept separate from those methods so that a
    // trim-safe caller (WithContext) never touches the RequiresUnreferencedCode surface.
    private static JsonSerializerOptions CreateOptions(bool web) => web
        ? new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            AllowTrailingCommas = true,
            Converters =
            {
                CreateEnumConverter(),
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
                CreateEnumConverter(),
                new DateTimeConverter(),
                new DateTimeOffsetConverter(),
                new TimeOnlyConverter()
            },
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            WriteIndented = true,
            ReferenceHandler = ReferenceHandler.Preserve
        };
}
