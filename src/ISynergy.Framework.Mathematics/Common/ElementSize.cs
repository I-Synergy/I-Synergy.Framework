using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ISynergy.Framework.Mathematics.Common;

/// <summary>
/// Gets the size, in bytes, of an array element described by a <see cref="Type"/> known only at run time.
/// </summary>
/// <remarks>
/// Primitive element types are resolved without reflection, so the common tensor operations stay trim- and
/// AOT-safe. These are the managed sizes, which is what <see cref="Buffer.BlockCopy"/> counts in
/// (<c>Marshal.SizeOf</c> reports the unmanaged size, e.g. 4 for <see cref="bool"/>).
/// </remarks>
internal static class ElementSize
{
    /// <summary>
    /// Gets the size of one element of <paramref name="type"/>.
    /// </summary>
    /// <param name="type">The element type.</param>
    /// <returns>The size in bytes.</returns>
    /// <exception cref="NotSupportedException">The type is not a primitive and dynamic code is not supported.</exception>
    public static int Of(Type type)
    {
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

        return MarshalSizeOf(type);
    }

    // Only reached for element types that are not primitives (custom structs). Marshal.SizeOf(Type) needs
    // runtime-generated marshalling code, so it is only attempted where dynamic code is available.
    [UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode",
        Justification = "Guarded by RuntimeFeature.IsDynamicCodeSupported; throws NotSupportedException otherwise.")]
    private static int MarshalSizeOf(Type type)
    {
        if (!RuntimeFeature.IsDynamicCodeSupported)
            throw new NotSupportedException($"The size of element type '{type}' cannot be determined without dynamic code. Use a primitive element type.");

        return Marshal.SizeOf(type);
    }
}
