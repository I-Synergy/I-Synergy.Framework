using System.Runtime.CompilerServices;

namespace ISynergy.Framework.Mathematics.Common;

/// <summary>
/// Gets the managed size, in bytes, of an array element described by a <see cref="Type"/> known only at run time.
/// </summary>
/// <remarks>
/// <para>
/// Primitive element types are resolved from their type code, decimal and Half have fixed sizes, and every other value
/// type (enum, struct) is resolved with <see cref="RuntimeHelpers.SizeOf(RuntimeTypeHandle)"/>. None of these paths
/// uses reflection or runtime code generation, so they hold under trimming and Native AOT.
/// </para>
/// <para>
/// These are the managed sizes, which is what <see cref="Buffer.BlockCopy"/> counts in. They are not the unmanaged
/// sizes that <c>Marshal.SizeOf</c> reports: a struct that holds one <see cref="bool"/> is 1 byte here, and
/// <c>Marshal.SizeOf</c> would report 4. Reference types have no element size and throw <see cref="NotSupportedException"/>.
/// </para>
/// </remarks>
internal static class ElementSize
{
    /// <summary>
    /// Gets the managed size of one element of <paramref name="type"/>.
    /// </summary>
    /// <param name="type">The element type. Must be a value type.</param>
    /// <returns>The size in bytes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> is <c>null</c>.</exception>
    /// <exception cref="NotSupportedException"><paramref name="type"/> is a reference type.</exception>
    public static int Of(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (type.IsPrimitive)
        {
            switch (Type.GetTypeCode(type))
            {
                case TypeCode.Boolean:
                case TypeCode.Byte:
                case TypeCode.SByte:
                    return sizeof(byte);
                case TypeCode.Char:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                    return sizeof(short);
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Single:
                    return sizeof(int);
                case TypeCode.Int64:
                case TypeCode.UInt64:
                case TypeCode.Double:
                    return sizeof(long);
            }
        }

        if (type == typeof(decimal))
            return sizeof(decimal);

        if (type == typeof(Half))
            return Unsafe.SizeOf<Half>();

        if (!type.IsValueType)
            throw new NotSupportedException($"Element type '{type}' is a reference type and has no element size. Use a value type.");

        return RuntimeHelpers.SizeOf(type.TypeHandle);
    }
}
