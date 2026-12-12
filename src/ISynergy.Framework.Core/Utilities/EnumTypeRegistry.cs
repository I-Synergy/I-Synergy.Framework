using ISynergy.Framework.Core.Enumerations;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace ISynergy.Framework.Core.Utilities;

/// <summary>
/// Holds the enum types that the framework reaches without a typed call: by name, for example in a XAML converter
/// parameter, and by value, for example when a converter receives an <see cref="Enum"/> and must return its description.
/// </summary>
/// <remarks>
/// <para>
/// Names are resolved without <see cref="Type.GetType(string)"/>, which the trimmer cannot follow. A name is resolved from
/// the type of the value being converted when that value is an enum with the same name, and otherwise from the types
/// registered with <see cref="Register{TEnum}"/>.
/// </para>
/// <para>
/// Registration is explicit and is never performed by a typed call. An <see cref="Enum"/>-typed value yields its description
/// only when its enum type is registered; otherwise <see cref="Extensions.EnumExtensions"/> returns the member name. The framework
/// registers <see cref="Themes"/>. Applications register every other enum type that they display through an
/// <see cref="Enum"/>-typed caller.
/// </para>
/// </remarks>
public static class EnumTypeRegistry
{
    private static readonly ConcurrentDictionary<string, Type> _types = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<Type, FieldInfo[]> _fields = new();

    static EnumTypeRegistry()
    {
        Register<Themes>();
    }

    /// <summary>
    /// Registers <typeparamref name="TEnum"/> so that it is resolvable by its full name and so that an
    /// <see cref="Enum"/>-typed value of this type yields its description.
    /// </summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    public static void Register<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] TEnum>()
        where TEnum : struct, Enum
    {
        _types[typeof(TEnum).FullName!] = typeof(TEnum);
        _fields[typeof(TEnum)] = typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static);
    }

    /// <summary>
    /// Resolves an enum type name.
    /// </summary>
    /// <param name="typeName">The full type name, optionally followed by an assembly name.</param>
    /// <param name="valueType">The type of the value being converted, used when it is the named enum.</param>
    /// <returns>The enum type, or <c>null</c> when the name cannot be resolved.</returns>
    public static Type? Resolve(string? typeName, Type? valueType = null)
    {
        if (string.IsNullOrWhiteSpace(typeName))
            return null;

        var separator = typeName.IndexOf(',');
        var fullName = (separator < 0 ? typeName : typeName[..separator]).Trim();

        if (valueType is { IsEnum: true } && string.Equals(valueType.FullName, fullName, StringComparison.Ordinal))
            return valueType;

        return _types.TryGetValue(fullName, out var type) ? type : null;
    }

    /// <summary>
    /// Gets the member fields captured when <paramref name="enumType"/> was registered.
    /// </summary>
    /// <param name="enumType">The enum type.</param>
    /// <param name="fields">The public static fields of the enum type when it is registered.</param>
    /// <returns><c>true</c> when the enum type is registered; otherwise <c>false</c>.</returns>
    internal static bool TryGetFields(Type enumType, [NotNullWhen(true)] out FieldInfo[]? fields) =>
        _fields.TryGetValue(enumType, out fields);
}
