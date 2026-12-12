using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Utilities;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Class EnumExtensions.
/// </summary>
/// <remarks>
/// <para>
/// The description methods come in two forms. The generic overloads for a statically known enum type read the
/// attribute from <c>typeof(TEnum)</c> and need no registration. The <see cref="Enum"/> overloads, which converters use
/// when they only hold a boxed value, read the attribute only for enum types registered with
/// <see cref="EnumTypeRegistry.Register{TEnum}"/>. For any other enum type they return the member name.
/// </para>
/// </remarks>
public static class EnumExtensions
{
    /// <summary>
    /// Gets the description of an enum value from the <see cref="DescriptionAttribute"/> of its member.
    /// </summary>
    /// <typeparam name="TEnum">The enum type, known at compile time. No registration is required.</typeparam>
    /// <param name="enumerationValue">The enumeration value.</param>
    /// <returns>The attribute text, or the member name when the member has no <see cref="DescriptionAttribute"/>.</returns>
    public static string GetDescription<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] TEnum>(this TEnum enumerationValue)
        where TEnum : struct, Enum
    {
        var name = enumerationValue.ToString();
        var field = typeof(TEnum).GetField(name, BindingFlags.Public | BindingFlags.Static);

        return GetText<DescriptionAttribute>(field, name, attribute => attribute.Description);
    }

    /// <summary>
    /// Gets the description of an enum value whose type is only known as <see cref="Enum"/>.
    /// </summary>
    /// <param name="enumerationValue">The enumeration value.</param>
    /// <returns>
    /// The attribute text when the enum type is registered with <see cref="EnumTypeRegistry.Register{TEnum}"/>;
    /// otherwise the member name.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="enumerationValue"/> is <see langword="null"/>.</exception>
    public static string GetDescription(this Enum enumerationValue)
    {
        TryGetDescription(enumerationValue, out var description);
        return description;
    }

    /// <summary>
    /// Gets the localized description of an enum value from the <see cref="LocalizedDescriptionAttribute"/> of its member.
    /// </summary>
    /// <typeparam name="TEnum">The enum type, known at compile time. No registration is required.</typeparam>
    /// <param name="enumerationValue">The enumeration value.</param>
    /// <returns>The localized attribute text, or the member name when the member has no <see cref="LocalizedDescriptionAttribute"/>.</returns>
    public static string GetLocalizedDescription<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] TEnum>(this TEnum enumerationValue)
        where TEnum : struct, Enum
    {
        var name = enumerationValue.ToString();
        var field = typeof(TEnum).GetField(name, BindingFlags.Public | BindingFlags.Static);

        return GetText<LocalizedDescriptionAttribute>(field, name, attribute => attribute.Description);
    }

    /// <summary>
    /// Gets the localized description of an enum value whose type is only known as <see cref="Enum"/>.
    /// </summary>
    /// <param name="enumerationValue">The enumeration value.</param>
    /// <returns>
    /// The localized attribute text when the enum type is registered with <see cref="EnumTypeRegistry.Register{TEnum}"/>;
    /// otherwise the member name.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="enumerationValue"/> is <see langword="null"/>.</exception>
    public static string GetLocalizedDescription(this Enum enumerationValue)
    {
        TryGetLocalizedDescription(enumerationValue, out var description);
        return description;
    }

    /// <summary>
    /// Tries to get the description of an enum value whose type is only known as <see cref="Enum"/>.
    /// </summary>
    /// <param name="enumerationValue">The enumeration value.</param>
    /// <param name="description">
    /// The attribute text, or the member name. The same value <see cref="GetDescription(Enum)"/> returns.
    /// </param>
    /// <returns><c>true</c> when the enum type is registered with <see cref="EnumTypeRegistry.Register{TEnum}"/>; otherwise <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="enumerationValue"/> is <see langword="null"/>.</exception>
    public static bool TryGetDescription(this Enum enumerationValue, out string description)
    {
        ArgumentNullException.ThrowIfNull(enumerationValue);

        var name = enumerationValue.ToString();

        if (!EnumTypeRegistry.TryGetFields(enumerationValue.GetType(), out var fields))
        {
            description = name;
            return false;
        }

        description = GetText<DescriptionAttribute>(fields.FirstOrDefault(field => field.Name == name), name, attribute => attribute.Description);
        return true;
    }

    /// <summary>
    /// Tries to get the localized description of an enum value whose type is only known as <see cref="Enum"/>.
    /// </summary>
    /// <param name="enumerationValue">The enumeration value.</param>
    /// <param name="description">
    /// The localized attribute text, or the member name. The same value <see cref="GetLocalizedDescription(Enum)"/> returns.
    /// </param>
    /// <returns><c>true</c> when the enum type is registered with <see cref="EnumTypeRegistry.Register{TEnum}"/>; otherwise <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="enumerationValue"/> is <see langword="null"/>.</exception>
    public static bool TryGetLocalizedDescription(this Enum enumerationValue, out string description)
    {
        ArgumentNullException.ThrowIfNull(enumerationValue);

        var name = enumerationValue.ToString();

        if (!EnumTypeRegistry.TryGetFields(enumerationValue.GetType(), out var fields))
        {
            description = name;
            return false;
        }

        description = GetText<LocalizedDescriptionAttribute>(fields.FirstOrDefault(field => field.Name == name), name, attribute => attribute.Description);
        return true;
    }

    /// <summary>
    /// Converts enum to a list of enum values.
    /// </summary>
    /// <param name="enumeration"></param>
    /// <returns></returns>
    public static List<Enum> ToList(this Type enumeration)
    {
        var list = new List<Enum>();

        if (enumeration.IsEnum)
            list.AddRange(EnumUtility.GetValues(enumeration));

        return list;
    }

    private static string GetText<TAttribute>(FieldInfo? field, string name, Func<TAttribute, string> text)
        where TAttribute : Attribute
    {
        var attribute = field?.GetCustomAttributes<TAttribute>(false).FirstOrDefault();

        return attribute is null ? name : text(attribute);
    }
}
