using System.Runtime.InteropServices;



namespace ISynergy.Framework.Mathematics.IO.Mat;

/// <summary>
/// The 8-byte array flags element of a MAT matrix. Only the array class is read; the remaining bytes
/// (the flags byte at offset 1 and the non-zero element count at offset 4) are skipped by the explicit size.
/// </summary>
[StructLayout(LayoutKind.Explicit, Pack = 1, Size = 8)]
internal struct ArrayFlags
{
    [FieldOffset(0)] public MatArrayType Class;
}

[Flags]
internal enum MatFlag : byte
{
    None = 0,
    Logical = 2,
    Global = 4,
    Complex = 8
}
