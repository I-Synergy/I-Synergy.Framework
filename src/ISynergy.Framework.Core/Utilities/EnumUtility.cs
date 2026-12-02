using ISynergy.Framework.Core.Exceptions;
using ISynergy.Framework.Core.Extensions;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.Serialization;

namespace ISynergy.Framework.Core.Utilities;

/// <summary>
/// Class EnumUtility.
/// </summary>
public static class EnumUtility
{
    /// <summary>
    /// If <see cref="Enum.IsDefined(Type, object)" /> returns false, this
    /// method throw a <see cref="UnexpectedEnumValueException" />.
    /// </summary>
    /// <param name="enumType">Type of the enum.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="UnexpectedEnumValueException"></exception>
    public static void ThrowIfUndefined(Type enumType, object value)
    {
        if (!Enum.IsDefined(enumType, value))
            throw new UnexpectedEnumValueException(enumType, value);
    }

    /// <summary>
    /// Gets the defined values of an enum type that is only known at run time, in ascending order of their value.
    /// </summary>
    /// <remarks>
    /// Trim- and AOT-safe replacement for <see cref="Enum.GetValues(Type)"/>, which has to create an array of the
    /// enum type at run time. The values are read as their underlying type and converted back with
    /// <see cref="Enum.ToObject(Type, object)"/>.
    /// </remarks>
    /// <param name="enumType">The enum type.</param>
    /// <returns>The defined values of <paramref name="enumType"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="enumType"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="enumType"/> is not an enum type.</exception>
    public static IEnumerable<Enum> GetValues(Type enumType)
    {
        ArgumentNullException.ThrowIfNull(enumType);

        if (!enumType.IsEnum)
            throw new ArgumentException($"Type '{enumType}' is not an enum type.", nameof(enumType));

        foreach (var underlying in Enum.GetValuesAsUnderlyingType(enumType))
            yield return (Enum)Enum.ToObject(enumType, underlying!);
    }

    /// <summary>
    /// Tries to enum.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="str">The string.</param>
    /// <param name="result">The result.</param>
    /// <returns><c>true</c> if <paramref name="str"/> matches an <see cref="EnumMemberAttribute"/> value of <typeparamref name="T"/>; otherwise, <c>false</c>.</returns>
    public static bool TryToEnum<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] T>(string str, out T result)
        where T : struct
    {
        var enumType = typeof(T);

        foreach (var name in Enum.GetNames(enumType).EnsureNotNull())
        {
            var enumMemberAttribute = ((EnumMemberAttribute[])enumType.GetRuntimeField(name)!.GetCustomAttributes(typeof(EnumMemberAttribute), true)).Single();

            if (enumMemberAttribute.Value == str)
            {
                result = (T)Enum.Parse(enumType, name, true);
                return true;
            }
        }

        result = default;
        return false;
    }

    /// <summary>
    /// Gets the unique flags.
    /// </summary>
    /// <param name="flags">The flags.</param>
    /// <returns>IEnumerable&lt;Enum&gt;.</returns>
    public static IEnumerable<Enum> GetUniqueFlags(this Enum flags)
    {
        ulong flag = 1;

        // Enum.GetValues(Type) is annotated RequiresDynamicCode. It is safe here: the type is an enum,
        // so the AOT compiler emits the enum metadata and GetValues never needs a runtime type factory.
        [UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode",
            Justification = "GetValues on an enum type is AOT-safe; the type is known to be an enum at the call site.")]
        static Enum[] ValuesOf(Type type) => Enum.GetValues(type).Cast<Enum>().ToArray();

        foreach (var value in ValuesOf(flags.GetType()).EnsureNotNull())
        {
            var bits = Convert.ToUInt64(value);

            while (flag < bits)
            {
                flag <<= 1;
            }

            if (flag == bits && flags.HasFlag(value))
            {
                yield return value;
            }
        }
    }
}
