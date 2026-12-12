using System.Collections;
using System.Diagnostics.CodeAnalysis;



namespace ISynergy.Framework.Mathematics.IO.NumPy;

/// <summary>
///     Provides static methods to save and load files saved in NumPy's .npz format.
/// </summary>
/// <seealso cref="NpyFormat" />
public static partial class NpzFormat
{
    /// <summary>
    ///     Loads an array of the specified type from an array of bytes.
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
    public static void Load<T>(byte[] bytes, out T value)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable, IStructuralComparable, IStructuralEquatable
    {
        using (var dict = Load<T>(bytes))
        {
            value = dict.Values.First();
        }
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
    public static void Load<T>(string path, out T value)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable, IStructuralComparable, IStructuralEquatable
    {
        using (var dict = Load<T>(path))
        {
            value = dict.Values.First();
        }
    }

    /// <summary>
    ///     Loads an array of the specified type from a file in the disk.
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
    public static void Load<T>(Stream stream, out T value)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable, IStructuralComparable, IStructuralEquatable
    {
        using (var dict = Load<T>(stream))
        {
            value = dict.Values.First();
        }
    }
    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     matrices of the specified type from an array of bytes.
    /// </summary>
    /// <typeparam name="T">The type to be loaded from the npy-formatted file.</typeparam>
    /// <param name="bytes">The bytes that contain the matrix to be loaded.</param>
    /// <returns>The array to be returned.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static NpzDictionary<T> Load<T>(byte[] bytes)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable, IStructuralComparable, IStructuralEquatable
    {
        return Load<T>(new MemoryStream(bytes));
    }

    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     matrices of the specified type from a file in the disk.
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
    public static NpzDictionary<T> Load<T>(string path, out NpzDictionary<T> value)
         where T : class,
         ICloneable,
         IList, ICollection, IEnumerable, IStructuralComparable, IStructuralEquatable
    {
        return value = Load<T>(new FileStream(path, FileMode.Open));
    }

    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     matrices of the specified type from a stream.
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
    public static NpzDictionary<T> Load<T>(Stream stream, out NpzDictionary<T> value)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable, IStructuralComparable, IStructuralEquatable
    {
        return value = Load<T>(stream);
    }
    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     matrices of the specified type from a file in the disk.
    /// </summary>
    /// <typeparam name="T">The type to be loaded from the npy-formatted file.</typeparam>
    /// <param name="path">The path to the file containing the matrix to be loaded.</param>
    /// <returns>The array to be returned.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static NpzDictionary<T> Load<T>(string path)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable, IStructuralComparable, IStructuralEquatable
    {
        return Load<T>(new FileStream(path, FileMode.Open));
    }

    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     matrices of the specified type from a stream.
    /// </summary>
    /// <typeparam name="T">The type to be loaded from the npy-formatted file.</typeparam>
    /// <param name="stream">The stream containing the matrix to be loaded.</param>
    /// <returns>The array to be returned.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static NpzDictionary<T> Load<T>(Stream stream)
        where T : class,
        ICloneable,
        IList, ICollection, IEnumerable, IStructuralComparable, IStructuralEquatable
    {
        return new(stream);
    }
    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     multi-dimensional matrices from an array of bytes.
    /// </summary>
    /// <param name="bytes">The bytes that contain the matrix to be loaded.</param>
    /// <returns>A collection of arrays.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static NpzDictionary<Array> LoadMatrix(byte[] bytes)
    {
        return LoadMatrix(new MemoryStream(bytes));
    }

    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     multi-dimensional matrices from a file in the disk.
    /// </summary>
    /// <param name="path">The path to the file containing the matrix to be loaded.</param>
    /// <returns>A collection of arrays.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static NpzDictionary<Array> LoadMatrix(string path)
    {
        return LoadMatrix(new FileStream(path, FileMode.Open));
    }

    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     multi-dimensional matrices from a stream.
    /// </summary>
    /// <param name="stream">The stream containing the matrix to be loaded.</param>
    /// <returns>A collection of arrays.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static NpzDictionary<Array> LoadMatrix(Stream stream)
    {
        return new NpzDictionary(stream, false);
    }
    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     jagged matrices from an array of bytes.
    /// </summary>
    /// <param name="bytes">The bytes that contain the matrix to be loaded.</param>
    /// <returns>A collection of arrays.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static NpzDictionary<Array> LoadJagged(byte[] bytes)
    {
        return LoadJagged(new MemoryStream(bytes));
    }

    /// <summary>
    ///     Gets a lazily-instantiated array that can be used to load
    ///     jagged matrices from a file in the disk.
    /// </summary>
    /// <param name="path">The path to the file containing the matrix to be loaded.</param>
    /// <returns>A collection of arrays.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static NpzDictionary<Array> LoadJagged(string path)
    {
        return LoadJagged(new FileStream(path, FileMode.Open));
    }

    /// <summary>
    ///     Loads a jagged array from a stream.
    /// </summary>
    /// <param name="stream">The stream containing the matrix to be loaded.</param>
    /// <param name="trim">Pass true to remove null or empty elements from the loaded array.</param>
    /// <returns>A jagged array containing the values available in the given stream.</returns>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public static NpzDictionary<Array> LoadJagged(Stream stream, bool trim = true)
    {
        return new NpzDictionary(stream, true);
    }
}
