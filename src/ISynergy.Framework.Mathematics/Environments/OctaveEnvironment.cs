using ISynergy.Framework.Mathematics.Common;
using ISynergy.Framework.Mathematics.Decompositions;
using ISynergy.Framework.Mathematics.Matrices;
using System.Reflection;
using ISynergy.Framework.Mathematics.Abstractions;



namespace ISynergy.Framework.Mathematics.Environments;

/// <summary>
///   Programming environment for Octave.
/// </summary>
///
/// <remarks>
/// <para>
///   This class implements a Domain Specific Language (DSL) for
///   C# which is remarkably similar to Octave. Please take a loook
///   on what is possible to do using this class in the examples
///   section.</para>
///
/// <para>
///   To use this class, inherit from <see cref="OctaveEnvironment"/>.
///   After this step, all code written inside your child class will
///   be able to use the syntax below:</para>
///
/// <para>
///   <strong>AOT Limitation:</strong> The base constructor uses reflection to auto-initialise
///   <c>Mat</c>-typed fields on derived classes. This makes <see cref="OctaveEnvironment"/>
///   subclasses incompatible with Native AOT and aggressive trimming. To use this class in an
///   AOT-published application, initialise all <c>Mat</c> fields explicitly in the field
///   declaration rather than relying on the automatic initialisation in the base constructor.
/// </para>
/// </remarks>
/// 
/// <example>
/// <para>
///   Using the <c>Mat</c> and <c>ret</c> keywords, it is possible
///   to replicate most of the Octave environment inside plain C#
///   code. The example below demonstrates how to compute the 
///   Singular Value Decomposition of a matrix, which in turn was
///   generated using <see cref="Matrix.Magic"/>.</para>
///   
/// <code>
///   // Declare local matrices
///   Mat u = _, s = _, v = _; 
///   
///   // Compute a new Mat
///   Mat M = magic(3) * 5;
///   
///   // Compute the SVD
///   ret [u, s, v] = svd(M);
///   
///   // Write the matrix
///   string str = u;
///   
///   /*
///        0.577350269189626 -0.707106781186548     0.408248290463863 
///   u =  0.577350269189626 -1.48007149071427E-16 -0.816496580927726 
///        0.577350269189626  0.707106781186548     0.408248290463863
///   */
/// </code>
/// 
/// <para>
///   It is also possible to ignore certain parameters by
///   providing a wildcard in the return structure:</para>
///   
/// <code>
///   // Declare local matrices
///   Mat u = _, v = _; 
///   
///   // Compute a new Mat
///   Mat M = magic(3) * 5;
///   
///   // Compute the SVD
///   ret [u, _, v] = svd(M); // the second argument is omitted
/// </code>
/// 
/// <para>
///   Standard matrix operations are also supported: </para>
///   
/// <code>
///   
///   Mat I = eye(3); // 3x3 identity matrix
///   
///   Mat A = I * 2;  // matrix-scalar multiplication
///   
///   Console.WriteLine(A);
///   //
///   //        2 0 0
///   //    A = 0 2 0
///   //        0 0 2
///   
///   Mat B = ones(3, 6); // 3x6 unit matrix
///   
///   Console.WriteLine(B);
///   //
///   //        1 1 1 1 1 1
///   //    B = 1 1 1 1 1 1
///   //        1 1 1 1 1 1
///   
///   Mat C = new double[,]
///   {
///       { 2, 2, 2, 2, 2, 2 },
///       { 2, 0, 0, 0, 0, 2 },
///       { 2, 2, 2, 2, 2, 2 },
///   };
///   
///   Mat D = A * B - C;
///   
///   Console.WriteLine(D);
///   //
///   //        0 0 0 0 0 0
///   //    C = 0 2 2 2 2 0
///   //        0 0 0 0 0 0
/// </code>
/// </example>
/// 
/// <seealso cref="Matrix"/>
///
public abstract class OctaveEnvironment
{
    /// <summary>
    ///   Whether to use octave indexing or not.
    /// </summary>
    /// 
    protected static bool UseOctaveDimensionIndexing
    {
        get { return _dimensionOffset == 1; }
        set { _dimensionOffset = (value) ? 1 : 0; }
    }

    private static int _dimensionOffset;
    /// <summary>Pi.</summary>
    protected static readonly double Pi = System.Math.PI;

    /// <summary>Machine epsilon.</summary>
    protected static readonly double Eps = Constants.DoubleEpsilon;

    // octave language commands
    /// <summary>Creates an identity matrix.</summary>
    protected static Mat eye(int size) { return Matrix.Identity(size); }
    /// <summary>Inverts a matrix.</summary>
    protected static Mat inv(Matrix<double> matrix) { return Matrix.Inverse(matrix.Array); }
    /// <summary>Inverts a matrix.</summary>
    protected static Mat pinv(Matrix<double> matrix) { return Matrix.PseudoInverse(matrix.Array); }
    /// <summary>Creates a unit matrix.</summary>
    protected static Mat ones(int size) { return Matrix.Ones(size, size); }
    /// <summary>Creates a unit matrix.</summary>
    protected static Mat ones(int n, int m) { return Matrix.Create(n, m, 1.0); }
    /// <summary>Creates a unit matrix.</summary>
    protected static Mat zeros(int size) { return Matrix.Square(size, 0.0); }
    /// <summary>Creates a unit matrix.</summary>
    protected static Mat zeros(int n, int m) { return Matrix.Create(n, m, 0.0); }
    /// <summary>Random vector.</summary>
    protected static Mat rand(int n, int m) { return Matrix.Random(n, m); }
    /// <summary>Size of a matrix.</summary>
    protected static double[] size(Matrix<double> m) { return [m.Array.GetLength(0), m.Array.GetLength(1)]; }
    /// <summary>Rank of a matrix.</summary>
    protected static int rank(Matrix<double> m) { return new SingularValueDecomposition(m).Rank; }
    /// <summary>Matrix sum vector.</summary>
    protected static double[] sum(Matrix<double> matrix) { return Matrix.Sum(matrix.Array, 0); }
    /// <summary>Sum of vector elements.</summary>
    protected static double sum(double[] vector) { return Matrix.Sum(vector); }
    /// <summary>Matrix sum vector.</summary>
    protected static double[] sum(Matrix<double> matrix, int dimension) { return Matrix.Sum(matrix.Array, dimension - _dimensionOffset); }
    /// <summary>Product of vector elements.</summary>
    protected static double prod(double[] vector) { return Matrix.Product(vector); }
    /// <summary>Rounding.</summary>
    protected static double round(double f) { return System.Math.Round(f); }
    /// <summary>Rounding.</summary>
    protected static double[] round(double[] f) { return Matrix.Round(f, 0); }
    /// <summary>Rounding.</summary>
    protected static double[,] round(Matrix<double> f) { return Matrix.Round(f.Array, 0); }
    /// <summary>Ceiling.</summary>
    protected static double ceil(double f) { return System.Math.Ceiling(f); }
    /// <summary>Ceiling.</summary>
    protected static double[] ceil(double[] f) { return Matrix.Ceiling(f); }
    /// <summary>Ceiling.</summary>
    protected static double[,] ceil(Matrix<double> f) { return Matrix.Ceiling(f.Array); }
    /// <summary>Flooring.</summary>
    protected static double floor(double f) { return System.Math.Floor(f); }
    /// <summary>Flooring.</summary>
    protected static double[] floor(double[] f) { return Matrix.Floor(f); }
    /// <summary>Flooring.</summary>
    protected static double[,] floor(Matrix<double> f) { return Matrix.Floor(f.Array); }
    /// <summary>Sin.</summary>
    protected static double sin(double d) { return System.Math.Sin(d); }
    /// <summary>Sin.</summary>
    protected static double[] sin(double[] d) { return Matrix.Apply(d, x => System.Math.Sin(x)); }
    /// <summary>Sin.</summary>
    protected static Mat sin(Matrix<double> d) { return Matrix.Apply(d.Array, x => System.Math.Sin(x)); }
    /// <summary>Cos.</summary>
    protected static double cos(double d) { return System.Math.Cos(d); }
    /// <summary>Cos.</summary>
    protected static double[] cos(double[] d) { return Matrix.Apply(d, x => System.Math.Cos(x)); }
    /// <summary>Cos.</summary>
    protected static Mat cos(Matrix<double> d) { return Matrix.Apply(d.Array, x => System.Math.Cos(x)); }
    /// <summary>Exponential value.</summary>
    protected static double exp(double d) { return System.Math.Exp(d); }
    /// <summary>Exponential value.</summary>
    protected static double[] exp(double[] d) { return Matrix.Apply(d, x => System.Math.Exp(x)); }
    /// <summary>Exponential value.</summary>
    protected static Mat exp(Matrix<double> d) { return Matrix.Apply(d.Array, x => System.Math.Exp(x)); }
    /// <summary>Absolute value.</summary>
    protected static double abs(double d) { return System.Math.Abs(d); }
    /// <summary>Absolute value.</summary>
    protected static double[] abs(double[] d) { return Matrix.Apply(d, x => System.Math.Abs(x)); }
    /// <summary>Absolute value.</summary>
    protected static Mat abs(Matrix<double> d) { return Matrix.Apply(d.Array, x => System.Math.Abs(x)); }
    /// <summary>Logarithm.</summary>
    protected static double log(double d) { return System.Math.Log(d); }
    /// <summary>Logarithm.</summary>
    protected static double[] log(double[] d) { return Matrix.Apply(d, x => System.Math.Log(x)); }
    /// <summary>Logarithm.</summary>
    protected static Mat log(Matrix<double> d) { return Matrix.Apply(d.Array, x => System.Math.Log(x)); }

    /// <summary>Creates a magic square matrix.</summary>
    protected static Mat magic(int n) { return Matrix.Magic(n); }

    // decompositions
    #region svd
    /// <summary>Singular value decomposition.</summary>
    protected static List<Mat> svd(Matrix<double> m)
    {
        var svd = new SingularValueDecomposition(m, true, true, true);
        return [svd.LeftSingularVectors, svd.DiagonalMatrix, svd.RightSingularVectors];
    }

    #endregion

    #region qr
    /// <summary>QR decomposition.</summary>
    protected static void qr(Matrix<double> m, out Matrix<double> Q, out Matrix<double> R)
    {
        var qr = new QrDecomposition(m);
        Q = new Matrix<double>(qr.OrthogonalFactor);
        R = new Matrix<double>(qr.UpperTriangularFactor);
    }

    /// <summary>QR decomposition.</summary>
    protected static void qr(Matrix<double> m, out Matrix<double> Q, out Matrix<double> R, out double[] d)
    {
        var qr = new QrDecomposition(m);
        Q = new Matrix<double>(qr.OrthogonalFactor);
        R = new Matrix<double>(qr.UpperTriangularFactor);
        d = qr.Diagonal;
    }
    #endregion

    #region eig
    /// <summary>Eigenvalue decomposition.</summary>
    protected static double[] eig(Matrix<double> a, out Matrix<double> V)
    {
        var eig = new EigenvalueDecomposition(a);
        V = new Matrix<double>(eig.Eigenvectors);
        return eig.RealEigenvalues;
    }

    /// <summary>Eigenvalue decomposition.</summary>
    protected static double[] eig(Matrix<double> a, out Matrix<double> V, out double[] im)
    {
        var eig = new EigenvalueDecomposition(a);
        V = new Matrix<double>(eig.Eigenvectors);
        im = eig.ImaginaryEigenvalues;
        return eig.RealEigenvalues;
    }

    /// <summary>Eigenvalue decomposition.</summary>
    protected static double[] eig(Matrix<double> a, Matrix<double> b, out Matrix<double> V)
    {
        var eig = new GeneralizedEigenvalueDecomposition(a, b);
        V = new Matrix<double>(eig.Eigenvectors);
        return eig.RealEigenvalues;
    }

    /// <summary>Eigenvalue decomposition.</summary>
    protected static double[] eig(Matrix<double> a, Matrix<double> b, out Matrix<double> V, out double[] im)
    {
        var eig = new GeneralizedEigenvalueDecomposition(a, b);
        V = new Matrix<double>(eig.Eigenvectors);
        im = eig.ImaginaryEigenvalues;
        return eig.RealEigenvalues;
    }

    /// <summary>Eigenvalue decomposition.</summary>
    protected static double[] eig(Matrix<double> a, Matrix<double> b, out Matrix<double> V, out double[] alphar, out double[] beta)
    {
        var eig = new GeneralizedEigenvalueDecomposition(a, b);
        V = new Matrix<double>(eig.Eigenvectors);
        beta = eig.Betas;
        alphar = eig.RealAlphas;
        return eig.RealEigenvalues;
    }

    /// <summary>Eigenvalue decomposition.</summary>
    protected static double[] eig(Matrix<double> a, Matrix<double> b, out Matrix<double> V, out double[] im, out double[] alphar, out double[] alphai, out double[] beta)
    {
        var eig = new GeneralizedEigenvalueDecomposition(a, b);
        V = new Matrix<double>(eig.Eigenvectors);
        im = eig.ImaginaryEigenvalues;
        beta = eig.Betas;
        alphar = eig.RealAlphas;
        alphai = eig.ImaginaryAlphas;
        return eig.RealEigenvalues;
    }
    #endregion

    #region chol
    /// <summary>Cholesky decomposition.</summary>
    protected static double[,] chol(Matrix<double> a)
    {
        var chol = new CholeskyDecomposition(a);
        return chol.LeftTriangularFactor;
    }
    #endregion

    /// <summary>
    ///   Matrix placeholder.
    /// </summary>
    /// 
    protected static Mat _
    {
        get { return new Mat(default(Matrix<double>)); }
    }

    /// <summary>
    ///   Return setter keyword.
    /// </summary>
    /// 
    protected readonly Retm ret = new Retm();

    /// <summary>
    ///   Return definition operator.
    /// </summary>
    /// 
    protected class Retm
    {
        /// <summary>
        ///   Can be used to set output arguments
        ///   to the output of another function.
        /// </summary>
        /// 
        public List<Mat> this[params Mat[] a]
        {
            set
            {
                int i = 0;
                foreach (var m in value)
                {
                    a[i++].Elements = m.Elements;
                }
            }
        }
    }

    /// <summary>
    ///   Matrix definition operator.
    /// </summary>
    /// 
    protected class Mat
    {
        /// <summary>
        ///   Inner matrix object.
        /// </summary>
        ///
        public double[,] Elements { get; set; }

        /// <summary>
        ///   Initializes a new instance of the <see cref="Mat"/> class.
        /// </summary>
        ///
        public Mat(Matrix<double> matrix)
        {
            this.Elements = matrix.Array;
        }

        /// <summary>
        ///   Multiplication operator
        /// </summary>
        /// 
        public static Mat operator *(Mat a, Mat b)
        {
            return Matrix.Dot(new Matrix<double>(a.Elements), new Matrix<double>(b.Elements));
        }

        /// <summary>
        ///   Multiplication operator
        /// </summary>
        /// 
        public static Mat operator *(Mat a, double x)
        {
            return new Matrix<double>(a.Elements).Multiply(x);
        }

        /// <summary>
        ///   Multiplication operator
        /// </summary>
        /// 
        public static Mat operator *(double x, Mat a)
        {
            return new Matrix<double>(a.Elements).Multiply(x);
        }

        /// <summary>
        ///   Addition operator
        /// </summary>
        /// 
        public static Mat operator +(Mat a, double x)
        {
            return a.Elements.Add(x);
        }

        /// <summary>
        ///   Addition operator
        /// </summary>
        /// 
        public static Mat operator +(double x, Mat a)
        {
            return a.Elements.Add(x);
        }

        /// <summary>
        ///   Addition operator
        /// </summary>
        /// 
        public static Mat operator +(Mat a, Mat b)
        {
            return a.Elements.Add(b.Elements);
        }

        /// <summary>
        ///   Subtraction operator
        /// </summary>
        /// 
        public static Mat operator -(Mat a, Mat b)
        {
            return new Matrix<double>(a.Elements).Subtract(new Matrix<double>(b.Elements));
        }

        /// <summary>
        ///   Subtraction operator
        /// </summary>
        /// 
        public static Mat operator -(Mat a, double x)
        {
            return new Matrix<double>(a.Elements).Subtract(x);
        }

        /// <summary>
        ///   Subtraction operator
        /// </summary>
        /// 
        public static Mat operator -(double x, Mat a)
        {
            return new Matrix<double>(a.Elements).Subtract(x);
        }

        /// <summary>
        ///   Equality operator.
        /// </summary>
        /// 
        public static bool operator ==(Mat a, Mat b)
        {
            return a.Elements.IsEqual(new Matrix<double>(b.Elements));
        }

        /// <summary>
        ///   Inequality operator.
        /// </summary>
        /// 
        public static bool operator !=(Mat a, Mat b)
        {
            return !a.Elements.IsEqual(new Matrix<double>(b.Elements));
        }

        /// <summary>
        ///   Implicit conversion from double[,].
        /// </summary>
        /// 
        public static implicit operator Mat(double[,] m)
        {
            return new Mat(new Matrix<double>(m));
        }

        /// <summary>
        ///   Implicit conversion to double[,].
        /// </summary>
        /// 
        public static implicit operator double[,](Mat m)
        {
            return m.Elements;
        }

        /// <summary>
        ///   Implicit conversion to string.
        /// </summary>
        /// 
        public static implicit operator string(Mat m)
        {
            if ((Object)m is null)
                return String.Empty;
            return Matrix.ToString(m.Elements, "e");
        }

        /// <summary>
        ///   Implicit conversion from list.
        /// </summary>
        /// 
        public static implicit operator Mat(List<Mat> m)
        {
            return m[0];
        }

        /// <summary>
        ///   Transpose operator.
        /// </summary>
        /// 
        public Mat t
        {
            get { return Elements.Transpose(); }
        }

        /// <summary>
        ///   Determines whether the specified <see cref="System.Object" /> is equal to this instance.
        /// </summary>
        /// 
        public override bool Equals(object obj)
        {
            Mat m = obj as Mat;
            if (m is not null)
                return this.Elements == m.Elements;

            return Elements.Equals(obj);
        }

        /// <summary>
        ///   Returns a hash code for this instance.
        /// </summary>
        /// 
        public override int GetHashCode()
        {
            // Mat is mutable (the DSL reassigns Elements in place), so its hash code cannot depend on
            // the matrix without breaking the Equals/GetHashCode contract. Equal instances share this value.
            return 0;
        }
    }

    /// <summary>
    ///   Initializes a new instance of the <see cref="OctaveEnvironment"/> class.
    /// </summary>
    /// <remarks>
    /// <para>
    ///   This constructor uses reflection (<c>Type.GetFields</c> and
    ///   <c>FieldInfo.SetValue</c>) to automatically initialise all
    ///   <c>Mat</c>-typed fields declared in derived classes. This pattern is not compatible with
    ///   Native AOT or aggressive trimming because the trimmer cannot statically determine which
    ///   fields will exist on unknown subclass types at compile time.
    /// </para>
    /// <para>
    ///   AOT-published applications that subclass <see cref="OctaveEnvironment"/> should initialise
    ///   their <c>Mat</c> fields explicitly (e.g., <c>Mat x = new Mat(null);</c>) rather than
    ///   relying on this automatic initialisation.
    /// </para>
    /// </remarks>
    protected OctaveEnvironment()
    {
        // Matrix fields declared by derived environments must be initialized by the derived type,
        // using the protected placeholder exposed by this class. The previous implementation
        // discovered them through non-public reflection, which required an accessibility bypass
        // and silently initialized fields the base class does not own.
    }
}
