using ISynergy.Framework.Core.Data.TestClasses;
using ISynergy.Framework.Core.Exceptions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Class EnumerableExtensionsTest.
/// </summary>
[TestClass]
public class EnumerableExtensionsTest
{
    private static readonly int[] ExpectedPage = [4, 5, 6, 7];

    /// <summary>
    /// Defines the test method NullEnumerableNonFailableTest.
    /// </summary>
    [TestMethod]
    public void NullEnumerableNonFailableTest()
    {
        IEnumerable<object>? list = null;
        bool result = false;

        foreach (object item in list.EnsureNotNull())
        {
        }

        result = true;

        Assert.IsTrue(result);
    }

    /// <summary>
    /// Defines the test method NullEnumerableFailableTest.
    /// </summary>
    [TestMethod]
    public void NullEnumerableFailableTest()
    {
        Assert.ThrowsAsync<NullReferenceException>(() => Task.FromResult(((IEnumerable<object>?)null)!.GetEnumerator()));
    }

    [TestMethod]
    [RequiresUnreferencedCode("ToDataTable reflects over the element type.")]
    public void IEnumerableTToDataTableTest()
    {
        List<Product> collection =
        [
            new Product { ProductId = Guid.NewGuid(), Name = "Test1" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test2" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test3" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test4" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test5" }
        ];

        if (collection is IEnumerable<Product> data)
        {
            System.Data.DataTable dataTable = data.ToDataTable("Test");

            Assert.IsNotNull(dataTable);
            Assert.HasCount(5, dataTable.Rows);
            Assert.DoesNotContain(nameof(Product.ProductGroups), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.Properties), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.Errors), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.Validator), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.HasErrors), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.IsDirty), dataTable.Columns);
        }
        else
        {
            throw new Exception();
        }
    }

    [TestMethod]
    [RequiresUnreferencedCode("ToDataTable reflects over the element type.")]
    public void IEnumerableToDataTableTest()
    {
        List<Product> collection =
        [
            new Product { ProductId = Guid.NewGuid(), Name = "Test1" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test2" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test3" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test4" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test5" }
        ];

        if (collection is IEnumerable data)
        {
            System.Data.DataTable dataTable = data.ToDataTable(typeof(Product), "Test");

            Assert.IsNotNull(dataTable);
            Assert.HasCount(5, dataTable.Rows);
            Assert.DoesNotContain(nameof(Product.ProductGroups), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.Properties), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.Errors), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.Validator), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.HasErrors), dataTable.Columns);
            Assert.DoesNotContain(nameof(Product.IsDirty), dataTable.Columns);
        }
        else
        {
            throw new Exception();
        }
    }

    /// <summary>
    /// Defines the test method CountPagesTest (ceiling page count, matching the EF overload).
    /// </summary>
    [TestMethod]
    [DataRow(35, 10, 4)]
    [DataRow(20, 10, 2)]
    [DataRow(8, 10, 1)]
    [DataRow(0, 10, 0)]
    public void CountPagesTest(int size, int pageSize, int pages)
    {
        IEnumerable<object> list = Enumerable.Repeat(new object(), size);

        Assert.AreEqual(pages, list.CountPages(pageSize));
    }

    /// <summary>
    /// Defines the test method ToPageTest.
    /// </summary>
    [TestMethod]
    [DataRow(35, 10, 0, 10)]
    [DataRow(35, 10, 3, 5)]
    [DataRow(8, 10, 0, 8)]
    public void ToPageTest(int size, int pageSize, int pageIndex, int count)
    {
        IEnumerable<int> list = Enumerable.Range(0, size);

        var page = list.ToPage(pageIndex, pageSize).ToList();

        Assert.HasCount(count, page);
        Assert.AreEqual(pageIndex * pageSize, page[0]);
    }

    private static readonly int[] expected = new[] { 1, 2, 3 };

    /// <summary>
    /// Defines the test method ToPageOrdersBeforePagingTest: the ordered overload sorts before paging.
    /// </summary>
    [TestMethod]
    public void ToPageOrdersBeforePagingTest()
    {
        IEnumerable<int> list = new[] { 5, 3, 1, 4, 2 };

        var page = list.ToPage(x => x, 0, 3).ToList();

        Assert.AreSequenceEqual(expected, page);
    }

    /// <summary>
    /// Defines the test method ToPageThrowsOnNegativePageIndexTest: reports the correct parameter name.
    /// </summary>
    [TestMethod]
    public void ToPageThrowsOnNegativePageIndexTest()
    {
        IEnumerable<int> list = Enumerable.Range(0, 10);

        var exception = Assert.ThrowsExactly<ArgumentBelowZeroException>(() => list.ToPage(-1, 10).ToList());

        Assert.AreEqual("pageIndex", exception.ParamName);
    }

    /// <summary>
    /// Defines the test method ToPageThrowsOnNonPositivePageSizeTest.
    /// </summary>
    [TestMethod]
    public void ToPageThrowsOnNonPositivePageSizeTest()
    {
        IEnumerable<int> list = Enumerable.Range(0, 10);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => list.ToPage(0, 0).ToList());
    }

    [Flags]
    private enum Rights
    {
        None = 0,
        Read = 1,
        Write = 2,
        Execute = 4,
    }

    private enum Plain
    {
        First = 1,
        Second = 2,
    }

    [TestMethod]
    public void HasAny_SharedFlag_IsTrue()
    {
        Assert.IsTrue((Rights.Read | Rights.Write).HasAny(Rights.Write | Rights.Execute));
    }

    [TestMethod]
    public void HasAny_NoSharedFlag_IsFalse()
    {
        Assert.IsFalse(Rights.Read.HasAny(Rights.Write | Rights.Execute));
    }

    [TestMethod]
    public void HasAny_DesiredFlagsAreNone_IsFalse()
    {
        Assert.IsFalse((Rights.Read | Rights.Write).HasAny(Rights.None));
    }

    [TestMethod]
    public void GetFlags_CombinedValue_ReturnsEachSetFlagInAscendingOrder()
    {
        var flags = (Rights.Read | Rights.Execute).GetFlags().ToList();

        Assert.AreSequenceEqual(new Enum[] { Rights.Read, Rights.Execute }, flags);
    }

    [TestMethod]
    public void GetFlags_ZeroValueWithNamedZeroMember_ReturnsThatMember()
    {
        var flags = Rights.None.GetFlags().ToList();

        Assert.AreSequenceEqual(new Enum[] { Rights.None }, flags);
    }

    [TestMethod]
    public void GetFlags_ValueWithUndefinedBit_ReturnsNothing()
    {
        var flags = ((Rights)8).GetFlags().ToList();

        Assert.IsEmpty(flags);
    }

    [TestMethod]
    public void GetIndividualFlags_CombinedValue_ReturnsSingleBitFlags()
    {
        var flags = (Rights.Write | Rights.Execute).GetIndividualFlags().ToList();

        Assert.AreSequenceEqual(new Enum[] { Rights.Write, Rights.Execute }, flags);
    }

    [TestMethod]
    public void GetIndividualFlags_ZeroValueWithoutNamedZeroMember_ReturnsNothing()
    {
        var flags = ((Plain)0).GetIndividualFlags().ToList();

        Assert.IsEmpty(flags);
    }

    [TestMethod]
    public void GetTypeOfT_List_ReturnsElementType()
    {
        IEnumerable<string> names = new List<string>();
        IEnumerable<int> numbers = Enumerable.Range(0, 2);

        Assert.AreEqual(typeof(string), names.GetTypeOfT());
        Assert.AreEqual(typeof(int), numbers.GetTypeOfT());
    }

    [TestMethod]
    public void CountPages_ItemsDoNotFillLastPage_RoundsUp()
    {
        Assert.AreEqual(4, Enumerable.Range(0, 10).CountPages(3));
        Assert.AreEqual(2, Enumerable.Range(0, 10).CountPages(5));
        Assert.AreEqual(0, Enumerable.Empty<int>().CountPages(5));
    }

    [TestMethod]
    public void CountPages_NonPositivePageSize_ThrowsArgumentOutOfRangeException()
    {
        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Enumerable.Range(0, 10).CountPages(0));

        Assert.AreEqual("pageSize", exception.ParamName);
    }

    [TestMethod]
    public void ToPage_PageIndexAndSize_ReturnsThatPage()
    {
        var page = Enumerable.Range(0, 10).ToPage(1, 4).ToList();

        Assert.AreSequenceEqual(ExpectedPage, page);
    }

    [TestMethod]
    public void ToPage_NegativePageIndex_ThrowsArgumentBelowZeroException()
    {
        var exception = Assert.ThrowsExactly<ArgumentBelowZeroException>(() => Enumerable.Range(0, 10).ToPage(-1, 4));

        Assert.AreEqual("pageIndex", exception.ParamName);
    }

    [TestMethod]
    public void ToPage_NonPositivePageSize_ThrowsArgumentOutOfRangeException()
    {
        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Enumerable.Range(0, 10).ToPage(0, 0));

        Assert.AreEqual("pageSize", exception.ParamName);
    }

    [TestMethod]
    public void ToPage_OrderedOverloadWithNullArguments_ThrowsArgumentNullException()
    {
        IEnumerable<int>? source = null;

        Assert.ThrowsExactly<ArgumentNullException>(() => source!.ToPage(x => x, 0, 1));
        Assert.ThrowsExactly<ArgumentNullException>(() => Enumerable.Range(0, 3).ToPage<int, int>(null!, 0, 1));
    }

    [TestMethod]
    public void ToPage_OrderedOverloadInvalidPaging_Throws()
    {
        Assert.ThrowsExactly<ArgumentBelowZeroException>(() => Enumerable.Range(0, 3).ToPage(x => x, -1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Enumerable.Range(0, 3).ToPage(x => x, 0, 0));
    }
}
