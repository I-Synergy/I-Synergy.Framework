using System.Diagnostics.CodeAnalysis;



namespace ISynergy.Framework.Mathematics.IO.NumPy;

/// <summary>
///     Lazily-loaded collection of arrays from a compressed .npz archive.
/// </summary>
/// <seealso cref="NpyFormat" />
/// <seealso cref="NpzFormat" />
public class NpzDictionary : NpzDictionary<Array>
{
    private readonly bool jagged;

    /// <summary>
    ///     Initializes a new instance of the <see cref="NpzDictionary{T}" /> class.
    /// </summary>
    /// <param name="stream">The stream from where the arrays should be loaded from.</param>
    /// <param name="jagged">
    ///     Pass true to deserialize matrices as jagged matrices. Pass false
    ///     to deserialize them as multi-dimensional matrices.
    /// </param>
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    public NpzDictionary(Stream stream, bool jagged)
        : base(stream)
    {
        this.jagged = jagged;
    }

    /// <summary>
    ///     Loads the array from the specified stream.
    /// </summary>
    [RequiresDynamicCode("The element type is only known at run time, so the array type may not be pre-compiled; not supported under Native AOT.")]
    [RequiresUnreferencedCode("Converts values through runtime type information (conversion operators / column types); not trim-compatible.")]
    protected override Array Load(Stream s)
    {
        if (jagged)
            return NpyFormat.LoadJagged(s);
        return NpyFormat.LoadMatrix(s);
    }
}
