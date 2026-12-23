using ISynergy.Framework.Mathematics.Common;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Mathematics.Matrices;
using System.Collections;
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics.CodeAnalysis;


namespace ISynergy.Framework.Mathematics.IO.Mat;

/// <summary>
///     Node object contained in <see cref="MatReader">.MAT file</see>.
///     A node can contain a matrix object, a string, or another nodes.
/// </summary>
public class MatNode : IEnumerable<MatNode>
{
    // Deepest cell, struct or matrix nesting that is read.
    private const int MaxNestingDepth = 100;

    // The largest array rank the runtime supports.
    private const int MaxRank = 32;

    private const int ReadChunkSize = 81_920;

    private readonly int bytes;

    private readonly bool compressed;

    private readonly int[] dimensions;
    private readonly MatReader matReader;
    private readonly long matrixOffset;
    private readonly MatDataType matType;

    private readonly int readBytes;

    private readonly BinaryReader reader;
    private readonly long startOffset;
    private readonly Type type;
    private object value;

    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    internal MatNode(MatReader matReader, BinaryReader reader, long offset, MatDataTag tag, bool lazy, int depth = 0)
    {
        if (depth > MaxNestingDepth)
            throw new InvalidDataException($"Malformed MAT file: elements are nested more than {MaxNestingDepth} levels deep.");

        // Reads one MAT data item per storage class inline, which keeps the binary layout in order.
        this.matReader = matReader;

        Fields = new Dictionary<string, MatNode>();

        startOffset = offset;
        this.reader = reader;

        if (tag.DataType == MatDataType.miCOMPRESSED)
        {
            compressed = true;

            // Read zlib's streams with Deflate using a little trick
            // http://george.chiramattel.com/blog/2007/09/deflatestream-block-length-does-not-match.html

            reader.ReadBytes(2); // ignore zlib headers

            reader = CreateDecompressionReader(reader.BaseStream);

            readBytes += 8;
            if (!reader.Read(out tag))
                throw new NotSupportedException("Invalid reader at position " + readBytes + ".");
        }

        if (tag.DataType != MatDataType.miMATRIX)
            throw new NotSupportedException("Unexpected data type at position " + readBytes + ".");

        readBytes += 8;
        MatDataTag flagsTag;
        if (!reader.Read(out flagsTag))
            throw new NotSupportedException("Invalid flags tag at position " + readBytes + ".");

        if (flagsTag.DataType != MatDataType.miUINT32)
            throw new NotSupportedException("Unexpected flags data type at position " + readBytes + ".");

        readBytes += 8;

        ArrayFlags flagsElement;
        if (!reader.Read(out flagsElement))
            throw new NotSupportedException("Invalid flags element at position " + readBytes + ".");

        if (flagsElement.Class == MatArrayType.mxOBJECT_CLASS)
            throw new NotSupportedException("Unexpected object class flag at position " + readBytes + ".");
        readBytes += 8;
        MatDataTag dimensionsTag;
        if (!reader.Read(out dimensionsTag))
            throw new NotSupportedException("Invalid dimensions tag at position " + readBytes + ".");

        if (dimensionsTag.DataType != MatDataType.miINT32)
            throw new NotSupportedException("Invalid dimensions data type at position " + readBytes + ".");

        if (dimensionsTag.NumberOfBytes < 0 || dimensionsTag.NumberOfBytes > MaxRank * sizeof(int))
            throw new InvalidDataException($"Malformed MAT file: invalid dimensions length {dimensionsTag.NumberOfBytes} at position {readBytes}.");

        var numberOfDimensions = dimensionsTag.NumberOfBytes / 4;
        dimensions = new int[numberOfDimensions];
        for (var i = dimensions.Length - 1; i >= 0; i--)
        {
            dimensions[i] = reader.ReadInt32();
            if (dimensions[i] < 0)
                throw new InvalidDataException($"Malformed MAT file: negative dimension at position {readBytes}.");
        }

        readBytes += dimensions.Length * 4;

        readBytes += 8;
        MatDataTag nameTag;
        if (!reader.Read(out nameTag))
            throw new NotSupportedException("Invalid name tag at position " + readBytes + ".");

        if (nameTag.DataType != MatDataType.miINT8)
            throw new NotSupportedException("Invalid name data type at position " + readBytes + ".");

        if (nameTag.IsSmallFormat)
        {
            // SmallData_Value is an inline 4-byte buffer. Guard against malformed MAT data
            // that could cause the string constructor to read past the 4-byte boundary.
            if (nameTag.SmallData_NumberOfBytes < 0 || nameTag.SmallData_NumberOfBytes > 4)
                throw new InvalidDataException($"Malformed MAT file: name small-data length {nameTag.SmallData_NumberOfBytes} exceeds the 4-byte fixed buffer at position {readBytes}.");
            Name = Encoding.UTF8.GetString(nameTag.SmallData_Value.AsSpan().Slice(0, nameTag.SmallData_NumberOfBytes));
        }
        else
        {
            readBytes += nameTag.NumberOfBytes;
            Name = Encoding.UTF8.GetString(ReadBlock(reader, nameTag.NumberOfBytes));
            align(reader, nameTag.NumberOfBytes);
        }

        Name = Name.Trim();

        if (flagsElement.Class == MatArrayType.mxSPARSE_CLASS)
        {
            readBytes += 8;
            MatDataTag irTag;
            if (!reader.Read(out irTag))
                throw new NotSupportedException("Invalid sparse row tag at position " + readBytes + ".");

            // read ir
            var ir = ReadInt32Array(reader, irTag.NumberOfBytes);
            align(reader, irTag.NumberOfBytes);

            readBytes += 8;
            MatDataTag icTag;
            if (!reader.Read(out icTag))
                throw new NotSupportedException("Invalid sparse column tag at position " + readBytes + ".");

            // read ic
            var ic = ReadInt32Array(reader, icTag.NumberOfBytes);
            align(reader, icTag.NumberOfBytes);
            // read values
            readBytes += 8;
            MatDataTag valuesTag;
            if (!reader.Read(out valuesTag))
                throw new NotSupportedException("Invalid values tag at position " + readBytes + ".");

            matType = valuesTag.DataType;
            type = MatReader.Translate(matType);
            var typeSize = ElementSize.Of(type);
            if (valuesTag.NumberOfBytes < 0 || valuesTag.NumberOfBytes % typeSize != 0)
                throw new InvalidDataException($"Malformed MAT file: invalid sparse values length {valuesTag.NumberOfBytes} at position {readBytes}.");

            bytes = valuesTag.NumberOfBytes;

            var rawData = GetBytes(reader);
            var array = Array.CreateInstance(type, rawData.Length / typeSize);
            Buffer.BlockCopy(rawData, 0, array, 0, rawData.Length);
            value = new MatSparse(ir, ic, array);
        }
        else if (flagsElement.Class == MatArrayType.mxCELL_CLASS)
        {
            long readBytes2 = 0;
            var toRead = tag.NumberOfBytes - readBytes;
            var cellI = 0;

            while (readBytes2 < toRead)
            {
                // Read first MAT data element
                MatDataTag elementTag;
                if (!reader.Read(out elementTag))
                    throw new NotSupportedException("Invalid element tag at position " + readBytes + ".");

                if (elementTag.NumberOfBytes < 0)
                    throw new InvalidDataException($"Malformed MAT file: negative element length at position {readBytes}.");

                // Create a new node from the current position
                var node = new MatNode(matReader, reader, offset, elementTag, false, depth + 1);

                node.Name = cellI++.ToString();

                Fields.Add(node.Name, node);

                readBytes2 += elementTag.NumberOfBytes + 8L;
            }
        }
        else if (flagsElement.Class == MatArrayType.mxSTRUCT_CLASS)
        {
            MatDataTag fieldNameLengthTag;
            if (!reader.Read(out fieldNameLengthTag))
                throw new NotSupportedException("Invalid struct field name length tag at position " + readBytes +
                                                ".");

            if (!fieldNameLengthTag.IsSmallFormat)
                throw new NotSupportedException(
                    "Small format struct field name length is not supported at position " + readBytes + ".");

            var fieldNameLength = MemoryMarshal.Read<int>(fieldNameLengthTag.SmallData_Value.AsSpan());

            if (fieldNameLengthTag.DataType != MatDataType.miINT32)
                throw new NotSupportedException("Unexpected struct field name length data type at position " +
                                                readBytes + ".");

            MatDataTag fieldNameTag;
            if (!reader.Read(out fieldNameTag))
                throw new NotSupportedException("Invalid struct field name at position " + readBytes + ".");

            if (fieldNameTag.DataType != MatDataType.miINT8)
                throw new NotSupportedException("Unexpected struct field name data type at position " + readBytes +
                                                ".");

            if (fieldNameLength <= 0)
                throw new InvalidDataException($"Malformed MAT file: invalid struct field name length {fieldNameLength} at position {readBytes}.");

            var fieldNames = ReadBlock(reader, fieldNameTag.NumberOfBytes);
            var names = new string[fieldNames.Length / fieldNameLength];
            for (var i = 0; i < names.Length; i++)
            {
                var charNames = fieldNames.AsSpan(i * fieldNameLength, fieldNameLength);
                var terminator = charNames.IndexOf((byte)0);
                names[i] = Encoding.UTF8.GetString(terminator < 0 ? charNames : charNames[..terminator]);
            }

            align(reader, fieldNameTag.NumberOfBytes);

            for (var i = 0; i < names.Length; i++)
            {
                Debug.WriteLine("reading " + names[i]);

                // Read first MAT data element
                MatDataTag elementTag;
                if (!reader.Read(out elementTag))
                    throw new NotSupportedException("Invalid struct element at position " + readBytes + ".");

                if (elementTag.DataType == MatDataType.miINT32)
                    throw new NotSupportedException("Unexpected struct element data type at position " + readBytes +
                                                    ".");

                // Create a new node from the current position
                var node = new MatNode(matReader, reader, offset, elementTag, false, depth + 1);

                node.Name = names[i];

                Fields.Add(node.Name, node);
            }
        }
        else
        {
            readBytes += 8;
            MatDataTag contentsTag;
            if (!reader.Read(out contentsTag))
                throw new NotSupportedException("Invalid contents tag at position " + readBytes + ".");

            if (contentsTag.IsSmallFormat)
            {
                matType = contentsTag.SmallData_Type;
                if (matType == MatDataType.miUTF8)
                {
                    // SmallData_Value is an inline 4-byte buffer. Guard against malformed MAT data
                    // that could cause the string constructor to read past the 4-byte boundary.
                    if (contentsTag.SmallData_NumberOfBytes < 0 || contentsTag.SmallData_NumberOfBytes > 4)
                        throw new InvalidDataException($"Malformed MAT file: content small-data length {contentsTag.SmallData_NumberOfBytes} exceeds the 4-byte fixed buffer at position {readBytes}.");
                    value = Encoding.UTF8.GetString(contentsTag.SmallData_Value.AsSpan().Slice(0, contentsTag.SmallData_NumberOfBytes));
                }
                else
                {
                    type = MatReader.Translate(matType);
                    var length = GetByteCount(ElementSize.Of(type));
                    if (length != contentsTag.SmallData_NumberOfBytes || length > 4)
                        throw new InvalidDataException($"Malformed MAT file: the dimensions do not match the data at position {readBytes}.");
                    var array = Array.CreateInstance(type, dimensions);
                    var rawData = new byte[4];
                    for (var i = 0; i < rawData.Length; i++)
                        rawData[i] = contentsTag.SmallData_Value[i];
                    Buffer.BlockCopy(rawData, 0, array, 0, (int)length);

                    if (matReader.Transpose)
                        array = array.Transpose();

                    value = array;
                }
            }
            else
            {
                matType = contentsTag.DataType;
                if (matType == MatDataType.miMATRIX)
                {
                    // Create a new node from the current position
                    value = new MatNode(matReader, reader, offset, contentsTag, false, depth + 1);
                }
                else if (matType == MatDataType.miUTF8)
                {
                    var utf8 = ReadBlock(reader, contentsTag.NumberOfBytes);
                    value = Encoding.UTF8.GetString(utf8);
                    align(reader, utf8.Length);
                }
                else
                {
                    type = MatReader.Translate(matType);
                    bytes = contentsTag.NumberOfBytes;

                    if (!lazy)
                        value = read(reader);
                }
            }
        }

        if (!compressed && lazy)
            matrixOffset = reader.BaseStream.Position;
    }

    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    private byte[] GetBytes(BinaryReader reader)
    {
        var rawData = ReadBlock(reader, bytes);
        align(reader, rawData.Length);

        if (matType == MatDataType.miINT64 || matType == MatDataType.miUINT64)
            for (var i = 7; i < rawData.Length; i += 8)
            {
                var b = rawData[i];
                var bit = (b & 1 << 6) != 0;
                if (bit)
                    rawData[i] |= 1 << 7;
                else
                    rawData[i] = (byte)(b & ~(1 << 7));
            }

        return rawData;
    }


    /// <summary>
    ///     Gets the name of this node.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    ///     Gets the child nodes contained at this node.
    /// </summary>
    public Dictionary<string, MatNode> Fields { get; }

    /// <summary>
    ///     Gets the object value contained at this node, if any.
    ///     Its type can be known by checking the <see cref="Type" />
    ///     property of this node.
    /// </summary>
    public object Value
    {
        [RequiresDynamicCode("Reading the value creates an array whose element type is only known at run time; not supported under Native AOT.")]
        get
        {
            if (value is null && type is not null)
                value = read();
            return value;
        }
    }

    /// <summary>
    ///     Gets the type of the object value contained in this node.
    /// </summary>
    public Type ValueType
    {
        [RequiresDynamicCode("Reading the value creates an array whose element type is only known at run time; not supported under Native AOT.")]
        get => Value.GetType();
    }

    /// <summary>
    ///     Gets the number of child objects contained in this node.
    /// </summary>
    public int Count => Fields.Count;

    /// <summary>
    ///     Gets the child fields contained under the given name.
    /// </summary>
    /// <param name="name">The name of the field to be retrieved.</param>
    public MatNode this[string name] => Fields[name];

    /// <summary>
    ///     Gets the child fields contained under the given name.
    /// </summary>
    /// <param name="name">The name of the field to be retrieved.</param>
    public MatNode this[int name] => Fields[name.ToString()];
    /// <summary>
    ///     Returns an enumerator that iterates through a collection.
    /// </summary>
    /// <returns>
    ///     An <see cref="T:System.Collections.IEnumerator" /> object that can be used to iterate through the collection.
    /// </returns>
    public IEnumerator<MatNode> GetEnumerator()
    {
        return Fields.Values.GetEnumerator();
    }

    /// <summary>
    ///     Returns an enumerator that iterates through a collection.
    /// </summary>
    /// <returns>
    ///     An <see cref="T:System.Collections.IEnumerator" /> object that can be used to iterate through the collection.
    /// </returns>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return Fields.Values.GetEnumerator();
    }

    /// <summary>
    ///     Gets the object value contained at this node, if any.
    ///     Its type can be known by checking the <see cref="Type" />
    ///     property of this node.
    /// </summary>
    /// <typeparam name="T">The object type, if known.</typeparam>
    /// <returns>The object stored at this node.</returns>
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public T GetValue<T>()
    {
        if (Value is T typedValue)
            return typedValue;

        if (typeof(T).IsArray)
        {
            var targetType = typeof(T).GetElementType();
            var src = Value as Array;
            var dst = Array.CreateInstance(targetType, dimensions);

            if (matReader.Transpose)
                dst = dst.Transpose();

            foreach (var idx in src.GetIndices())
                dst.SetValue(Convert.ChangeType(src.GetValue(idx), targetType), idx);

            return (T)Convert.ChangeType(dst, typeof(T));
        }

        throw new InvalidCastException();
    }

    private BinaryReader CreateDecompressionReader(Stream compressedStream) =>
        new(new MatDecompressionStream(
            new DeflateStream(compressedStream, CompressionMode.Decompress, true), matReader));

    // Returns the size of an array with the declared dimensions, or -1 when it cannot be allocated.
    private long GetByteCount(int elementSize)
    {
        if (dimensions.Contains(0))
            return 0;

        long total = elementSize;
        foreach (var dimension in dimensions)
        {
            total *= dimension;
            if (total > int.MaxValue)
                return -1;
        }

        return total;
    }

    // Reads exactly "count" bytes. The count comes from the file, so it is checked against what the source can
    // still provide, and a source of unknown length is read in chunks so memory only grows with real data.
    private static byte[] ReadBlock(BinaryReader reader, int count)
    {
        var stream = reader.BaseStream;
        var available = stream switch
        {
            MatDecompressionStream decompression => decompression.Remaining,
            { CanSeek: true } => stream.Length - stream.Position,
            _ => long.MaxValue
        };

        if (count < 0 || count > available)
            throw new InvalidDataException($"Malformed MAT file: an element declares {count} bytes, more than the data that is available.");

        if (stream.CanSeek || count <= ReadChunkSize)
        {
            var buffer = new byte[count];
            if (stream.ReadAtLeast(buffer, count, throwOnEndOfStream: false) != count)
                throw new InvalidDataException("Malformed MAT file: the data ends early.");

            return buffer;
        }

        using var collected = new MemoryStream();
        var chunk = new byte[ReadChunkSize];
        var remaining = count;
        while (remaining > 0)
        {
            var read = stream.Read(chunk, 0, Math.Min(chunk.Length, remaining));
            if (read == 0)
                throw new InvalidDataException("Malformed MAT file: the data ends early.");

            collected.Write(chunk, 0, read);
            remaining -= read;
        }

        return collected.ToArray();
    }

    private static int[] ReadInt32Array(BinaryReader reader, int byteCount)
    {
        var raw = ReadBlock(reader, byteCount);
        var result = new int[raw.Length / sizeof(int)];
        Buffer.BlockCopy(raw, 0, result, 0, result.Length * sizeof(int));
        return result;
    }

    private static void align(BinaryReader reader, int rreadBytes)
    {
        var mod = rreadBytes % 8;
        if (mod != 0) // need to be 8 bytes aligned
            reader.ReadBytes(8 - mod);
    }

    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    private Array read()
    {
        var dataReader = this.reader;

        if (compressed)
        {
            dataReader.BaseStream.Seek(startOffset + 8 + 2, SeekOrigin.Begin);
            dataReader = CreateDecompressionReader(dataReader.BaseStream);
            ReadBlock(dataReader, readBytes);
        }
        else
        {
            dataReader.BaseStream.Seek(matrixOffset, SeekOrigin.Begin);
        }

        var array = read(dataReader);

        return array;
    }

    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    private Array read(BinaryReader reader)
    {
        // The array is only allocated once the declared dimensions are known to match the data that is present.
        if (GetByteCount(ElementSize.Of(type)) != bytes)
            throw new InvalidDataException("Malformed MAT file: the dimensions do not match the data length.");

        var rawData = GetBytes(reader);
        var array = Array.CreateInstance(type, dimensions);
        Buffer.BlockCopy(rawData, 0, array, 0, rawData.Length);
        if (matReader.Transpose)
            array = array.Transpose();
        return array;
    }
}