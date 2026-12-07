using ISynergy.Framework.Core.Data.TestClasses;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Class CollectionExtensionsTests.
/// </summary>
[TestClass]
public class CollectionExtensionsTests
{
    /// <summary>
    /// Defines the test method NullObservableCollectionNonFailableTest.
    /// </summary>
    [TestMethod]
    public void NullObservableCollectionNonFailableTest()
    {
        ObservableCollection<object>? list = null;
        Assert.IsNotNull(list.EnsureNotNull());
    }

    /// <summary>
    /// Defines the test method NullObservableCollectionFailableTest.
    /// </summary>
    [TestMethod]
    public void NullObservableCollectionFailableTest()
    {
        Assert.Throws<NullReferenceException>(() => ((ObservableCollection<object>?)null)!.GetEnumerator());
    }

    /// <summary>
    /// ICollectionTToDataTable Test
    /// </summary>
    [TestMethod]
    [RequiresUnreferencedCode("ToDataTable reflects over the element type.")]
    public void ICollectionTToDataTableTest()
    {
        List<Product> collection =
        [
            new Product { ProductId = Guid.NewGuid(), Name = "Test1" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test2" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test3" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test4" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test5" }
        ];

        if (collection is ICollection<Product> data)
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

    /// <summary>
    /// ICollectionToDataTable Test
    /// </summary>
    [TestMethod]
    [RequiresUnreferencedCode("ToDataTable reflects over the element type.")]
    public void ICollectionToDataTableTest()
    {
        List<Product> collection =
        [
            new Product { ProductId = Guid.NewGuid(), Name = "Test1" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test2" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test3" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test4" },
            new Product { ProductId = Guid.NewGuid(), Name = "Test5" }
        ];

        if (collection is ICollection data)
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

    [TestMethod]
    public void CanMoveItemUp_ItemAfterFirst_ReturnsTrue()
    {
        var list = new List<string> { "a", "b", "c" };

        Assert.IsTrue(list.CanMoveItemUp("b"));
    }

    [TestMethod]
    public void CanMoveItemUp_FirstItem_ReturnsFalse()
    {
        var list = new List<string> { "a", "b", "c" };

        Assert.IsFalse(list.CanMoveItemUp("a"));
    }

    [TestMethod]
    public void CanMoveItemUp_NullItem_ReturnsFalse()
    {
        var list = new List<string> { "a", "b" };

        Assert.IsFalse(list.CanMoveItemUp(null));
    }

    [TestMethod]
    public void CanMoveItemUp_SingleItemList_ReturnsFalse()
    {
        var list = new List<string> { "a" };

        Assert.IsFalse(list.CanMoveItemUp("a"));
    }
}
