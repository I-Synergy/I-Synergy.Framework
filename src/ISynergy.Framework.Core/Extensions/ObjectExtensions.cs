using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Object extensions providing utility methods for type conversion and reflection.
/// </summary>
public static class ObjectExtensions
{
    private static readonly JsonSerializerOptions DefaultJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Perform a deep copy of the object using JSON serialization.
    /// </summary>
    /// <typeparam name="T">The type of object being copied.</typeparam>
    /// <param name="source">The object instance to copy.</param>
    /// <returns>The copied object.</returns>
    /// <exception cref="InvalidOperationException">Thrown when source is null.</exception>
    /// <remarks>
    /// This overload uses reflection-based JSON serialization and is not AOT-safe.
    /// For AOT-compatible code, use <see cref="Clone{T}(T, JsonSerializerContext)"/> instead.
    /// </remarks>
    [RequiresDynamicCode("JsonSerializer.Serialize/Deserialize<T> without a JsonSerializerContext requires runtime code generation for types not covered by System.Text.Json's built-in fast paths; not supported under NativeAOT. Use Clone<T>(T, JsonSerializerContext) instead.")]
    [RequiresUnreferencedCode("Reflection-based JSON serialization is not trim-compatible. Use Clone<T>(T, JsonSerializerContext) instead.")]
    public static T Clone<T>(this T source)
    {
        if (source is null)
            throw new InvalidOperationException("Source cannot be null");

        var serialized = JsonSerializer.Serialize(source);
        return JsonSerializer.Deserialize<T>(serialized, DefaultJsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize cloned object");
    }

    /// <summary>
    /// Perform a deep copy of the object using JSON serialization with a source-generated <see cref="JsonSerializerContext"/>.
    /// This overload is fully AOT-safe.
    /// </summary>
    /// <typeparam name="T">The type of object being copied.</typeparam>
    /// <param name="source">The object instance to copy.</param>
    /// <param name="context">
    /// A <see cref="JsonSerializerContext"/> that includes type metadata for <typeparamref name="T"/>.
    /// Create one with <c>[JsonSerializable(typeof(T))]</c> on a <c>partial class</c> that inherits <see cref="JsonSerializerContext"/>.
    /// </param>
    /// <returns>The copied object.</returns>
    /// <exception cref="InvalidOperationException">Thrown when source is null or deserialization fails.</exception>
    public static T Clone<T>(this T source, JsonSerializerContext context)
    {
        if (source is null)
            throw new InvalidOperationException("Source cannot be null");

        var typeInfo = context.GetTypeInfo(typeof(T))
            ?? throw new InvalidOperationException($"No type info registered for {typeof(T).FullName} in the provided JsonSerializerContext.");

        var serialized = JsonSerializer.Serialize(source, typeInfo);
        return (T)(JsonSerializer.Deserialize(serialized, typeInfo)
            ?? throw new InvalidOperationException("Failed to deserialize cloned object"));
    }

    /// <summary>
    /// Checks if type is a nullable type.
    /// </summary>
    /// <typeparam name="T">A type object.</typeparam>
    /// <param name="self">The type to check.</param>
    /// <returns><c>true</c> if the type is nullable; otherwise, <c>false</c>.</returns>
    public static bool IsNullableType<T>(this T self) where T : Type =>
        !self.IsValueType || Nullable.GetUnderlyingType(self) is not null;

    /// <summary>
    /// Converts an object into another type, irrespective of whether
    /// the conversion can be done at compile time or not.
    /// </summary>
    /// <typeparam name="T">The destination type.</typeparam>
    /// <param name="value">The value to be converted.</param>
    /// <returns>The result of the conversion or null if conversion fails.</returns>
    [RequiresUnreferencedCode("Converts through conversion operators discovered on the runtime input type; they may be trimmed.")]
    public static T? To<T>(this object? value) =>
        (T?)To(value, typeof(T));

    /// <summary>
    /// Converts an object into another type, irrespective of whether
    /// the conversion can be done at compile time or not.
    /// </summary>
    /// <param name="value">The value to be converted.</param>
    /// <param name="type">The type that the value should be converted to.</param>
    /// <returns>The result of the conversion or null if conversion fails.</returns>
    [RequiresUnreferencedCode("Converts through conversion operators discovered on the runtime input type; they may be trimmed.")]
    public static object? To(
        this object? value,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor
            | DynamicallyAccessedMemberTypes.PublicMethods
            | DynamicallyAccessedMemberTypes.PublicFields)] Type type)
    {
        if (value is null)
            return type.IsValueType ? Activator.CreateInstance(type) : null;

        if (type.IsInstanceOfType(value))
            return value;

        // Handle enum conversion
        if (type.GetTypeInfo().IsEnum)
        {
            var numericValue = System.Convert.ChangeType(value, typeof(int));
            return Enum.ToObject(type, numericValue);
        }

        var inputType = value.GetType();

        // Handle Nullable<T>
        if (type.GetTypeInfo().IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>))
        {
            var implicitMethod = type.GetMethod("op_Implicit", [inputType]);
            if (implicitMethod is not null)
                return implicitMethod.Invoke(null, [value]);
        }

        // Look for explicit/implicit conversion operators
        var conversionMethod = FindConversionMethod(value, inputType, type);
        if (conversionMethod is not null)
            return conversionMethod.Invoke(null, [value]);

        // Fall back to ChangeType
        return System.Convert.ChangeType(value, type);
    }

    /// <summary>
    /// Checks whether an object implements a method with the given name.
    /// </summary>
    /// <param name="obj">The object to check.</param>
    /// <param name="methodName">The name of the method.</param>
    /// <returns><c>true</c> if the method exists; otherwise, <c>false</c>.</returns>
    [RequiresUnreferencedCode("Looks up a method by name on the runtime type; the method may be trimmed.")]
    public static bool HasMethod(this object? obj, string methodName)
    {
        if (obj is null)
            return false;

        try
        {
            return obj.GetType().GetMethod(methodName) is not null;
        }
        catch (AmbiguousMatchException)
        {
            // Multiple methods with same name exist, which means method does exist
            return true;
        }
    }

    /// <summary>
    /// Determines whether the object has a property with the specified name.
    /// </summary>
    /// <param name="obj">The object.</param>
    /// <param name="propertyName">Name of the property.</param>
    /// <returns><c>true</c> if the property exists; otherwise, <c>false</c>.</returns>
    [RequiresUnreferencedCode("Looks up a property by name on the runtime type; the property may be trimmed.")]
    public static bool HasProperty(this object? obj, string propertyName)
    {
        if (obj is null)
            return false;

        try
        {
            return obj.GetType().GetRuntimeProperty(propertyName) is not null;
        }
        catch (AmbiguousMatchException)
        {
            // Multiple properties with same name exist, which means property does exist
            return true;
        }
    }

    /// <summary>
    /// Determines whether <c>a > b</c>.
    /// </summary>
    /// <typeparam name="T">Type implementing IComparable.</typeparam>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <returns><c>true</c> if a is greater than b; otherwise, <c>false</c>.</returns>
    public static bool IsGreaterThan<T>(this T a, object? b) where T : IComparable =>
        a.CompareTo(b) > 0;

    /// <summary>
    /// Determines whether <c>a >= b</c>.
    /// </summary>
    /// <typeparam name="T">Type implementing IComparable.</typeparam>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <returns><c>true</c> if a is greater than or equal to b; otherwise, <c>false</c>.</returns>
    public static bool IsGreaterThanOrEqual<T>(this T a, object? b) where T : IComparable =>
        a.CompareTo(b) >= 0;

    /// <summary>
    /// Determines whether <c>a &lt; b</c>.
    /// </summary>
    /// <typeparam name="T">Type implementing IComparable.</typeparam>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <returns><c>true</c> if a is less than b; otherwise, <c>false</c>.</returns>
    public static bool IsLessThan<T>(this T a, object? b) where T : IComparable =>
        a.CompareTo(b) < 0;

    /// <summary>
    /// Determines whether <c>a &lt;= b</c>.
    /// </summary>
    /// <typeparam name="T">Type implementing IComparable.</typeparam>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <returns><c>true</c> if a is less than or equal to b; otherwise, <c>false</c>.</returns>
    public static bool IsLessThanOrEqual<T>(this T a, object? b) where T : IComparable =>
        a.CompareTo(b) <= 0;

    /// <summary>
    /// Serializes (converts) a structure to a byte array using marshaling.
    /// </summary>
    /// <typeparam name="T">The structure type to serialize.</typeparam>
    /// <param name="value">The structure to be serialized.</param>
    /// <returns>The byte array containing the serialized structure.</returns>
    public static byte[] ToByteArray<T>(this T value) where T : struct
    {
        var size = Marshal.SizeOf(value);
        var rawData = new byte[size];
        var handle = GCHandle.Alloc(rawData, GCHandleType.Pinned);

        try
        {
            Marshal.StructureToPtr(value, handle.AddrOfPinnedObject(), false);
            return rawData;
        }
        finally
        {
            handle.Free();
        }
    }

    /// <summary>
    /// Finds an explicit or implicit conversion method between types.
    /// </summary>
    [RequiresUnreferencedCode("Enumerates conversion operators on the runtime input type; they may be trimmed.")]
    private static MethodInfo? FindConversionMethod(
        object value,
        Type inputType,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type outputType)
    {
        var methods = new List<MethodInfo>();
        methods.AddRange(inputType.GetMethods(BindingFlags.Public | BindingFlags.Static));
        methods.AddRange(outputType.GetMethods(BindingFlags.Public | BindingFlags.Static));

        foreach (var method in methods)
        {
            if (!method.IsPublic || !method.IsStatic)
                continue;

            if ((method.Name != "op_Implicit" && method.Name != "op_Explicit") || method.ReturnType != outputType)
                continue;

            var parameters = method.GetParameters();
            if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(value))
                return method;
        }

        return null;
    }
}
