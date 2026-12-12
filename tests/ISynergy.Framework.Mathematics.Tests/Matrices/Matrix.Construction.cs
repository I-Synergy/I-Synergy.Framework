using ISynergy.Framework.Mathematics.Matrices;
using ISynergy.Framework.Mathematics.Vectors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Mathematics.Tests;
public partial class MatrixTest
{

    [TestMethod]
    public void create_nullable_test()
    {
        double?[] ones = Vector.Ones<double?>(5);
        Assert.AreSequenceEqual(new double?[] { 1, 1, 1, 1, 1 }, ones);
    }

    [TestMethod]
    [RequiresDynamicCode("The test exercises the reflection-based, dynamic-code Array and Matrix helpers.")]
    public void CreateJaggedTest()
    {
        Array jagged = Jagged.Zeros<int>(2, 3, 1);

        foreach (int[] idx in jagged.GetIndices(deep: true))
        {
            Assert.AreEqual(0, jagged.GetValue(deep: true, indices: idx));
            jagged.SetValue(idx.Sum(), deep: true, indices: idx);
        }

        int[][][] expected =
        [
            new int[][] { [0], [1], [2] },
            new int[][] { [1], [2], [3] }
        ];

        Assert.IsTrue(expected.IsEqual(jagged));
    }

    [TestMethod]
    [RequiresDynamicCode("The test exercises the reflection-based, dynamic-code Array and Matrix helpers.")]
    public void CreateMatrixTest()
    {
        Array matrix = Matrix.Zeros<int>(2, 3, 1);

        foreach (int[] idx in matrix.GetIndices())
        {
            Assert.AreEqual(0, matrix.GetValue(deep: true, indices: idx));
            matrix.SetValue(idx.Sum(), deep: true, indices: idx);
        }

        int[,,] expected =
        {
            { { 0 }, { 1 }, { 2 } },
            { { 1 }, { 2 }, { 3 } }
        };

        Assert.IsTrue(expected.IsEqual(matrix));
    }

    [TestMethod]
    public void EnumerateJaggedTest()
    {
        int[][][] input =
        [
            new int[][] { [0], [1], [2] },
            new int[][] { [1], [2], [3] }
        ];

        int[] expected = [0, 1, 2, 1, 2, 3];

        List<int> actual = [];
        foreach (object obj in Jagged.Enumerate(input, [2, 3, 1]))
            actual.Add((int)obj);

        Assert.IsTrue(expected.IsEqual(actual.ToArray()));

        actual.Clear();
        foreach (int obj in Jagged.Enumerate<int>(input, [2, 3, 1]))
            actual.Add(obj);

        Assert.IsTrue(expected.IsEqual(actual.ToArray()));
    }

    [TestMethod]
    public void EnumerateJaggedTest2()
    {
        int[][] input =
        [
            [0, 1, 2],
            [1, 2, 3]
        ];

        int[] expected = [0, 1, 2, 1, 2, 3];

        List<int> actual = [];
        foreach (object obj in Jagged.Enumerate(input, [2]))
            actual.AddRange((int[])obj);

        Assert.IsTrue(expected.IsEqual(actual.ToArray()));

        actual.Clear();
        foreach (int[] obj in Jagged.Enumerate<int[]>(input, [2]))
            actual.AddRange(obj);

        Assert.IsTrue(expected.IsEqual(actual.ToArray()));
    }

    [TestMethod]
    public void EnumerateJaggedNoShapeTest()
    {
        int[][][] input =
        [
            new int[][] { [0], [1], [2] },
            new int[][] { [1], [2], [3] }
        ];

        int[] expected = [0, 1, 2, 1, 2, 3];

        List<int> actual = [];
        foreach (object obj in Jagged.Enumerate(input))
            actual.Add((int)obj);

        Assert.IsTrue(expected.IsEqual(actual.ToArray()));

        actual.Clear();
        foreach (int obj in Jagged.Enumerate<int>(input))
            actual.Add(obj);

        Assert.IsTrue(expected.IsEqual(actual.ToArray()));
    }

    [TestMethod]
    public void EnumerateJaggedVariableLengthTest()
    {
        int[][][] input =
        [
            new int[][] { [0], [1] },
            new int[][] { [9], [], [3] }
        ];

        int[] expected = [0, 1, 0, 9, 0, 3];

        List<int> actual = [];
        foreach (object obj in Jagged.Enumerate(input, [2, 3, 1]))
            actual.Add(obj is null ? 0 : (int)obj);

        Assert.IsTrue(expected.IsEqual(actual.ToArray()));

        actual.Clear();
        foreach (int obj in Jagged.Enumerate<int>(input, [2, 3, 1]))
            actual.Add(obj);

        Assert.IsTrue(expected.IsEqual(actual.ToArray()));
    }


    [TestMethod]
    public void StackTest()
    {
        double[] x1 = Vector.Ones(1000);
        double[] y1 = Vector.Zeros(1000);

        double[,] w1 = Matrix.Stack(x1, y1).Transpose();

        Assert.AreEqual(1000, w1.Rows());
        Assert.AreEqual(2, w1.Columns());
        Assert.AreEqual(w1.Length, x1.Length + y1.Length);

        for (int i = 0; i < x1.Length; i++)
        {
            Assert.AreEqual(1, x1[i]);
            Assert.AreEqual(1, w1[i, 0]);
        }

        for (int i = 0; i < y1.Length; i++)
        {
            Assert.AreEqual(0, y1[i]);
            Assert.AreEqual(0, w1[i, 1]);
        }

        double[] x = w1.GetColumn(0);
        double[] y = w1.GetColumn(1);

        Assert.IsTrue(x.IsEqual(x1));
        Assert.IsTrue(y.IsEqual(y1));
    }
}
