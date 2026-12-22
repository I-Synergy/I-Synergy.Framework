using ISynergy.Framework.Mathematics.Matrices;
using System.Collections;
using System.Globalization;
using System.Text;
using System.Diagnostics.CodeAnalysis;


namespace ISynergy.Framework.Mathematics.IO.NumPy;

/// <summary>
///     Provides static methods to save and load files saved in NumPy's .npy format.
/// </summary>
/// <seealso cref="NpzFormat" />
public static partial class NpyFormat
{
    private const long DefaultMaxNonSeekableStreamBytes = 268_435_456;

    // Bounds the arrays created for a shape that holds no data, such as (n, 0), and the rank of any shape.
    private const long MaxEmptyShapeElements = 1_000_000;
    private const int MaxRank = 32;

    private static long maxNonSeekableStreamBytes = DefaultMaxNonSeekableStreamBytes;

    /// <summary>
    ///     Gets or sets the largest declared data size, in bytes, that is loaded from a stream that cannot seek.
    /// </summary>
    /// <value>
    ///     The limit in bytes. The default is 256 MiB (268,435,456 bytes). A stream that cannot seek, such as a
    ///     zip entry, has no known length, so the size declared in the header is capped instead of being bounded by
    ///     the bytes remaining. Seekable streams are still bounded by the bytes remaining.
    /// </value>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than or equal to zero.</exception>
    /// <remarks>
    ///     The limit is process-wide. Raise it only for data from a trusted source.
    /// </remarks>
    public static long MaxNonSeekableStreamBytes
    {
        get => System.Threading.Volatile.Read(ref maxNonSeekableStreamBytes);
        set
        {
            if (value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "The limit must be greater than zero.");

            System.Threading.Volatile.Write(ref maxNonSeekableStreamBytes, value);
        }
    }

    /// <summary>
    ///     Loads an array of the specified type from a byte array.
    /// </summary>
    /// <typeparam name="T">The type to be loaded from the npy-formatted file.</typeparam>
    /// <param name="bytes">The bytes that contain the matrix to be loaded.</param>
    /// <returns>The array to be returned.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static T Load<T>(byte[] bytes)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable, IStructuralComparable, IStructuralEquatable
    {
        if (typeof(T).IsJagged())
            return LoadJagged(bytes).To<T>();
        return LoadMatrix(bytes).To<T>();
    }

    /// <summary>
    ///     Loads an array of the specified type from a file in the disk.
    /// </summary>
    /// <typeparam name="T">The type to be loaded from the npy-formatted file.</typeparam>
    /// <param name="bytes">The bytes that contain the matrix to be loaded.</param>
    /// <param name="value">
    ///     The object to be read. This parameter can be used to avoid the
    ///     need of specifying a generic argument to this function.
    /// </param>
    /// <returns>The array to be returned.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static T Load<T>(byte[] bytes, out T value)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable
        , IStructuralComparable, IStructuralEquatable
    {
        return value = Load<T>(bytes);
    }

    /// <summary>
    ///     Loads an array of the specified type from a file in the disk.
    /// </summary>
    /// <typeparam name="T">The type to be loaded from the npy-formatted file.</typeparam>
    /// <param name="path">The path to the file containing the matrix to be loaded.</param>
    /// <param name="value">
    ///     The object to be read. This parameter can be used to avoid the
    ///     need of specifying a generic argument to this function.
    /// </param>
    /// <returns>The array to be returned.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static T Load<T>(string path, out T value)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable
        , IStructuralComparable, IStructuralEquatable
    {
        return value = Load<T>(path);
    }

    /// <summary>
    ///     Loads an array of the specified type from a stream.
    /// </summary>
    /// <typeparam name="T">The type to be loaded from the npy-formatted file.</typeparam>
    /// <param name="stream">The stream containing the matrix to be loaded.</param>
    /// <param name="value">
    ///     The object to be read. This parameter can be used to avoid the
    ///     need of specifying a generic argument to this function.
    /// </param>
    /// <returns>The array to be returned.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static T Load<T>(Stream stream, out T value)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable
        , IStructuralComparable, IStructuralEquatable
    {
        return value = Load<T>(stream);
    }

    /// <summary>
    ///     Loads an array of the specified type from a file in the disk.
    /// </summary>
    /// <param name="path">The path to the file containing the matrix to be loaded.</param>
    /// <returns>The array to be returned.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static T Load<T>(string path)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable
        , IStructuralComparable, IStructuralEquatable
    {
        using (var stream = new FileStream(path, FileMode.Open))
        {
            return Load<T>(stream);
        }
    }

    /// <summary>
    ///     Loads an array of the specified type from a stream.
    /// </summary>
    /// <typeparam name="T">The type to be loaded from the npy-formatted file.</typeparam>
    /// <param name="stream">The stream containing the matrix to be loaded.</param>
    /// <returns>The array to be returned.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static T Load<T>(Stream stream)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable
        , IStructuralComparable, IStructuralEquatable
    {
        if (typeof(T).IsJagged())
            return LoadJagged(stream).To<T>();
        return LoadMatrix(stream).To<T>();
    }
    /// <summary>
    ///     Loads a multi-dimensional array from an array of bytes.
    /// </summary>
    /// <param name="bytes">The bytes that contain the matrix to be loaded.</param>
    /// <returns>A multi-dimensional array containing the values available in the given stream.</returns>
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static Array LoadMatrix(byte[] bytes)
    {
        using (var stream = new MemoryStream(bytes))
        {
            return LoadMatrix(stream);
        }
    }

    /// <summary>
    ///     Loads a multi-dimensional array from a file in the disk.
    /// </summary>
    /// <param name="path">The path to the file containing the matrix to be loaded.</param>
    /// <returns>A multi-dimensional array containing the values available in the given stream.</returns>
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static Array LoadMatrix(string path)
    {
        using (var stream = new FileStream(path, FileMode.Open))
        {
            return LoadMatrix(stream);
        }
    }

    /// <summary>
    ///     Loads a multi-dimensional array from a stream.
    /// </summary>
    /// <param name="stream">The stream containing the matrix to be loaded.</param>
    /// <returns>A multi-dimensional array containing the values available in the given stream.</returns>
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static Array LoadMatrix(Stream stream)
    {
        using (var reader = new BinaryReader(stream, Encoding.ASCII
            , true
        ))
        {
            parseReader(reader, out var bytes, out var type, out var shape);

            Array matrix = Matrix.Zeros(type, shape);

            if (type == typeof(string))
                return readStringMatrix(reader, matrix, bytes);
            return readValueMatrix(reader, matrix, bytes, shape);
        }
    }

    /// <summary>
    ///     Loads a jagged array from an array of bytes.
    /// </summary>
    /// <param name="bytes">The bytes that contain the matrix to be loaded.</param>
    /// <returns>A jagged array containing the values available in the given stream.</returns>
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    public static Array LoadJagged(byte[] bytes)
    {
        using (var stream = new MemoryStream(bytes))
        {
            return LoadJagged(stream);
        }
    }

    /// <summary>
    ///     Loads a jagged array from a file in the disk.
    /// </summary>
    /// <param name="path">The path to the file containing the matrix to be loaded.</param>
    /// <returns>A jagged array containing the values available in the given stream.</returns>
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    public static Array LoadJagged(string path)
    {
        using (var stream = new FileStream(path, FileMode.Open))
        {
            return LoadJagged(stream);
        }
    }

    /// <summary>
    ///     Loads a jagged array from a stream.
    /// </summary>
    /// <param name="stream">The stream containing the matrix to be loaded.</param>
    /// <param name="trim">Pass true to remove null or empty elements from the loaded array.</param>
    /// <returns>A jagged array containing the values available in the given stream.</returns>
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    public static Array LoadJagged(Stream stream, bool trim = true)
    {
        using (var reader = new BinaryReader(stream, Encoding.ASCII
            , true
        ))
        {
            parseReader(reader, out var bytes, out var type, out var shape);

            var matrix = Jagged.Zeros(type, shape);

            if (type == typeof(string))
            {
                var result = readStringMatrix(reader, matrix, bytes);

                if (trim)
                    return result.Trim();
                return result;
            }

            return readValueJagged(reader, matrix, bytes, shape);
        }
    }
    private static Array readValueMatrix(BinaryReader reader, Array matrix, int bytes, int[] shape)
    {
        var buffer = new byte[GetByteCount(bytes, shape)];

        ReadExactly(reader, buffer, buffer.Length);
        Buffer.BlockCopy(buffer, 0, matrix, 0, buffer.Length);

        return matrix;
    }

    private static Array readValueJagged(BinaryReader reader, Array matrix, int bytes, int[] shape)
    {
        var buffer = new byte[GetByteCount(bytes, shape[shape.Length - 1])];

        var firsts = new int[shape.Length - 1];
        for (var i = 0; i < firsts.Length; i++)
            firsts[i] = -1;

        foreach (var p in matrix.GetIndices(true))
        {
            var changed = false;
            for (var i = 0; i < firsts.Length; i++)
                if (firsts[i] != p[i])
                {
                    firsts[i] = p[i];
                    changed = true;
                }

            if (!changed)
                continue;

            var arr = (Array)matrix.GetValue(true, firsts);

            ReadExactly(reader, buffer, buffer.Length);
            Buffer.BlockCopy(buffer, 0, arr, 0, buffer.Length);
        }

        return matrix;
    }

    // A null string is stored as a zero byte followed by bytes that all have the maximum value.
    private static bool IsNullString(byte[] buffer) =>
        buffer[0] == byte.MinValue && !buffer.AsSpan(1).ContainsAnyExcept(byte.MaxValue);

    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    private static Array readStringMatrix(BinaryReader reader, Array matrix, int bytes)
    {
        if (bytes <= 0)
            throw new InvalidDataException($"Invalid NumPy string element size {bytes}: must be greater than zero.");

        var buffer = new byte[bytes];

        foreach (var p in matrix.GetIndices(true))
        {
            ReadExactly(reader, buffer, bytes);

            if (IsNullString(buffer))
            {
                matrix.SetValue(null, true, p);
                continue;
            }

            // Find the null terminator within the buffer bounds so we never read past it.
            // Using Encoding.ASCII.GetString is safe and avoids a null-terminated pointer read.
            var nullIdx = Array.IndexOf(buffer, (byte)0);
            var strLen = nullIdx >= 0 ? nullIdx : bytes;
            var s = System.Text.Encoding.ASCII.GetString(buffer, 0, strLen);
            matrix.SetValue(s, true, p);
        }

        return matrix;
    }
    private static void parseReader(BinaryReader reader, out int bytes, out Type t, out int[] shape)
    {
        bytes = 0;
        t = null;
        shape = null;

        // The first 8 bytes are the magic string "\x93NUMPY" followed by the major and minor format version.
        var prefix = reader.ReadBytes(8);
        if (prefix.Length != 8)
            throw new InvalidDataException("The NumPy data ends before its header.");

        if (prefix[0] != 0x93 || prefix[1] != (byte)'N' || prefix[2] != (byte)'U' || prefix[3] != (byte)'M'
            || prefix[4] != (byte)'P' || prefix[5] != (byte)'Y')
            throw new InvalidDataException("The data does not start with the NumPy magic string.");

        var major = prefix[6]; // 1
        var minor = prefix[7]; // 0

        if (major != 1 || minor != 0)
            throw new NotSupportedException();

        var len = reader.ReadUInt16();

        var chars = reader.ReadChars(len);
        if (chars.Length != len)
            throw new InvalidDataException("The NumPy header is shorter than its declared length.");

        var header = new string(chars);

        var type = readHeaderValue(header, "'descr': '", '\'');
        t = GetType(type, out bytes, out var isLittleEndian);

        if (isLittleEndian.HasValue && !isLittleEndian.Value)
            throw new NotSupportedException("Big-endian NumPy format is not supported.");

        var fortranText = readHeaderValue(header, "'fortran_order': ", ',');
        if (!bool.TryParse(fortranText.Trim(), out var fortran))
            throw new InvalidDataException($"Invalid NumPy fortran_order value '{fortranText.Trim()}': expected True or False.");

        if (fortran)
            throw new NotSupportedException("Fortran-order (column-major) NumPy format is not supported.");

        shape = parseShape(readHeaderValue(header, "'shape': (", ')'));

        // Only string dtypes can declare a width of zero; no element of that width holds data.
        if (bytes <= 0)
            throw new InvalidDataException($"Invalid NumPy element size {bytes} in dtype '{type}'.");

        ValidateShape(reader, shape, bytes);
    }

    /// <summary>
    /// Returns the text between <paramref name="mark"/> and the next <paramref name="terminator"/>, failing with
    /// <see cref="InvalidDataException"/> when either is missing from the header.
    /// </summary>
    private static string readHeaderValue(string header, string mark, char terminator)
    {
        var start = header.IndexOf(mark, StringComparison.Ordinal);
        if (start < 0)
            throw new InvalidDataException($"The NumPy header does not contain {mark}.");

        start += mark.Length;

        var end = header.IndexOf(terminator, start);
        if (end < 0)
            throw new InvalidDataException($"The NumPy header value after {mark} is not terminated.");

        return header.Substring(start, end - start);
    }

    /// <summary>
    /// Parses the comma-separated dimensions of a header shape. NumPy writes a one-dimensional shape with a
    /// trailing comma, "(2,)"; the empty entry is dropped.
    /// </summary>
    private static int[] parseShape(string text)
    {
        var parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var shape = new int[parts.Length];

        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out shape[i]))
                throw new InvalidDataException($"Invalid NumPy shape dimension '{parts[i].Trim()}' in the header.");
        }

        return shape;
    }

    /// <summary>
    /// Returns the number of bytes needed for an array of <paramref name="elementSize"/>-byte elements with the given
    /// shape, failing with <see cref="InvalidDataException"/> when the count overflows.
    /// </summary>
    private static int GetByteCount(int elementSize, params int[] dimensions)
    {
        try
        {
            var total = elementSize;
            foreach (var dimension in dimensions)
                total = checked(total * dimension);

            return total;
        }
        catch (OverflowException exception)
        {
            throw new InvalidDataException("The NumPy shape in the header is too large to be loaded.", exception);
        }
    }

    // Bounds the arrays that a jagged load allocates for a shape that holds no elements.
    private static void ValidateEmptyShape(int[] shape)
    {
        long outer = 1;
        foreach (var dimension in shape.Where(dimension => dimension != 0))
        {
            outer *= dimension;
            if (outer > MaxEmptyShapeElements)
                throw new InvalidDataException(
                    $"The NumPy shape of an empty array has dimensions whose product exceeds {MaxEmptyShapeElements}.");
        }
    }

    /// <summary>
    /// Rejects a negative dimension, or a shape that needs more bytes than the stream still holds, before any array is allocated.
    /// A stream that cannot seek has no known length, so its declared size is capped by <see cref="MaxNonSeekableStreamBytes"/>.
    /// </summary>
    private static void ValidateShape(BinaryReader reader, int[] shape, int elementSize)
    {
        if (shape.Length > MaxRank)
            throw new InvalidDataException($"The NumPy shape has more than {MaxRank} dimensions.");

        foreach (var dimension in shape)
        {
            if (dimension < 0)
                throw new InvalidDataException($"Invalid NumPy shape dimension {dimension}: must not be negative.");
        }

        var nonSeekableLimit = MaxNonSeekableStreamBytes;

        // The element width sizes the buffer for string data even when the shape is empty, so it is bounded too.
        if (elementSize > nonSeekableLimit)
            throw new InvalidDataException($"The NumPy element size {elementSize} bytes exceeds the {nonSeekableLimit} byte limit.");

        // An array with a zero-length dimension holds no elements and needs no data, so the data length does not
        // bound the other dimensions. Jagged arrays still allocate one array per entry of the outer dimensions.
        if (shape.Contains(0))
        {
            ValidateEmptyShape(shape);
            return;
        }

        var seekable = reader.BaseStream.CanSeek;
        var available = seekable
            ? reader.BaseStream.Length - reader.BaseStream.Position
            : nonSeekableLimit;

        // Each factor is at least 1 here and at most int.MaxValue, and the running product never exceeds
        // "available" (a long), so Int128 cannot overflow.
        Int128 needed = elementSize;
        foreach (var dimension in shape)
        {
            needed *= dimension;

            if (needed > available)
            {
                if (seekable)
                    throw new InvalidDataException("The NumPy data is shorter than the shape in its header.");

                throw new InvalidDataException(
                    $"The NumPy header declares at least {needed} bytes, more than the {nonSeekableLimit} byte limit for streams that cannot seek. " +
                    "Raise NpyFormat.MaxNonSeekableStreamBytes to load it.");
            }
        }
    }

    /// <summary>
    /// Reads exactly <paramref name="count"/> bytes, failing when the stream ends first instead of leaving zeros.
    /// </summary>
    private static void ReadExactly(BinaryReader reader, byte[] buffer, int count)
    {
        var offset = 0;
        while (offset < count)
        {
            var read = reader.Read(buffer, offset, count - offset);
            if (read == 0)
                throw new InvalidDataException("The NumPy data is shorter than the shape in its header.");

            offset += read;
        }
    }

    private static Type GetType(string dtype, out int bytes, out bool? isLittleEndian)
    {
        // A dtype is a byte-order character, a type code and a size, such as "<f8".
        if (dtype.Length < 3)
            throw new InvalidDataException($"Invalid NumPy dtype '{dtype}' in the header.");

        isLittleEndian = IsLittleEndian(dtype);

        if (!int.TryParse(dtype.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out bytes))
            throw new InvalidDataException($"Invalid NumPy element size in dtype '{dtype}'.");

        var typeCode = dtype.Substring(1);

        if (typeCode == "b1")
            return typeof(bool);
        if (typeCode == "i1")
            return typeof(sbyte);
        if (typeCode == "i2")
            return typeof(short);
        if (typeCode == "i4")
            return typeof(int);
        if (typeCode == "i8")
            return typeof(long);
        if (typeCode == "u1")
            return typeof(byte);
        if (typeCode == "u2")
            return typeof(ushort);
        if (typeCode == "u4")
            return typeof(uint);
        if (typeCode == "u8")
            return typeof(ulong);
        if (typeCode == "f4")
            return typeof(float);
        if (typeCode == "f8")
            return typeof(double);
        if (typeCode.StartsWith('S'))
            return typeof(string);

        throw new NotSupportedException();
    }

    private static bool? IsLittleEndian(string type)
    {
        bool? littleEndian = null;

        switch (type[0])
        {
            case '<':
                littleEndian = true;
                break;
            case '>':
                littleEndian = false;
                break;
            case '|':
                littleEndian = null;
                break;
            default:
                throw new NotSupportedException("The specified NumPy data type is not supported.");
        }

        return littleEndian;
    }
}