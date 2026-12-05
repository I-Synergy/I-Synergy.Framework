using ISynergy.Framework.Core.Attributes;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace ISynergy.Framework.Physics.Extensions;

/// <summary>
/// Enumeration extensions.
/// </summary>
public static class EnumExtensions
{
    /// <summary>
    /// Gets the Symbol.
    /// </summary>
    /// <typeparam name="T">The enum type to retrieve the symbol for.</typeparam>
    /// <param name="enumerationValue">The enumeration value.</param>
    /// <returns>
    /// The symbol string defined by <see cref="SymbolAttribute"/> on the enum member, or the
    /// result of <c>ToString()</c> if no <see cref="SymbolAttribute"/> is present.
    /// </returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="enumerationValue"/> is not an enum type.</exception>
    /// <remarks>
    /// <para>
    ///   This method uses reflection (<c>Type.GetField</c> and
    ///   <c>MemberInfo.GetCustomAttributes</c>) to retrieve the <see cref="SymbolAttribute"/> at runtime.
    ///   The generic parameter is annotated with <see cref="DynamicallyAccessedMemberTypes.PublicFields"/>: an enum
    ///   member is a public static field, so the trimmer keeps the fields for every caller that names the enum type.
    ///   The lookup goes through the field rather than <c>Type.GetMember</c>, which needs the full public member set
    ///   and makes the Native AOT compiler report <c>IL3050</c> at every call site.
    /// </para>
    /// <para>
    ///   For the smallest trimmed footprint, replace calls to this method with a static dictionary lookup
    ///   that maps each enum value to its symbol string using compile-time-known string literals.
    /// </para>
    /// </remarks>
    public static string GetSymbol<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] T>(this T enumerationValue)
        where T : struct
    {
        // typeof(T) carries the generic parameter's annotation. The where T : struct constraint excludes Nullable<T>.
        Type type = typeof(T);

        if (!type.IsEnum)
            throw new ArgumentException("EnumerationValue must be of Enum type", nameof(enumerationValue));

        //Tries to find a DescriptionAttribute for a potential friendly name
        //for the enum
        // An enum member is a public static field; a value that is not a single defined member yields no field.
        FieldInfo? field = type.GetField(enumerationValue.ToString()!, BindingFlags.Public | BindingFlags.Static);

        if (field is not null)
        {
            object[] attrs = field.GetCustomAttributes(typeof(SymbolAttribute), false);

            if (attrs is not null && attrs.Length > 0)
                return ((SymbolAttribute)attrs[0]).Symbol;
        }

        //If we have no description attribute, just return the ToString of the enum
        return enumerationValue.ToString()!;
    }
}
