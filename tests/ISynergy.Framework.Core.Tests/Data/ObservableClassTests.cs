using ISynergy.Framework.Core.Data.TestClasses;
using ISynergy.Framework.Core.Extensions;

namespace ISynergy.Framework.Core.Data;

/// <summary>
/// Class ObservableClassTests.
/// </summary>
[TestClass]
public class ObservableClassTests
{
    // Check when object is initialized that it's clean.
    /// <summary>
    /// Defines the test method CheckIfObjectAfterInitializationIsClean_1.
    /// </summary>
    [TestMethod]
    public void CheckIfObjectAfterInitializationIsClean_1()
    {
        Product product = new()
        {
            Name = "Test1"
        };
        product.MarkAsClean();

        Assert.IsFalse(product.IsDirty);
    }

    /// <summary>
    /// Defines the test method CheckIfObjectAfterInitializationIsClean_2.
    /// </summary>
    [TestMethod]
    public void CheckIfObjectAfterInitializationIsClean_2()
    {
        Product product = new()
        {
            Name = "Test2"
        };
        product.MarkAsClean();

        Assert.IsFalse(product.IsDirty);
    }

    /// <summary>
    /// Defines the test method CheckIfObjectAfterInitializationIsClean_3.
    /// </summary>
    [TestMethod]
    public void CheckIfObjectAfterInitializationIsClean_3()
    {
        Product product = new(
            Guid.NewGuid(),
            "Test3",
            1,
            100);

        Assert.IsFalse(product.IsDirty);
    }

    // Check when object is initialized that it's not dirty
    /// <summary>
    /// Defines the test method CheckIfObjectAfterInitializationIsDirty_1.
    /// </summary>
    [TestMethod]
    public void CheckIfObjectAfterInitializationIsDirty_1()
    {
        Product product = new()
        {
            Name = "Test1"
        };

        Assert.IsTrue(product.IsDirty);
    }

    /// <summary>
    /// Defines the test method CheckIfObjectAfterInitializationIsDirty_2.
    /// </summary>
    [TestMethod]
    public void CheckIfObjectAfterInitializationIsDirty_2()
    {
        Product product = new()
        {
            Name = "Test2",
            Date = DateTimeOffset.Now
        };

        Assert.IsTrue(product.IsDirty);
    }

    /// <summary>
    /// Defines the test method CheckIfObjectAfterInitializationIsDirty_3.
    /// </summary>
    [TestMethod]
    public void CheckIfObjectAfterInitializationIsDirty_3()
    {
        Product product = new(
            Guid.NewGuid(),
            "Test3",
            1,
            100)
        {
            Date = null
        };

        Assert.IsTrue(product.IsDirty);
    }

    /// <summary>
    /// Test to check if property with Required or Identity attributes and has a null value generates an validation error.
    /// </summary>
    [TestMethod]
    public void TestIfNullValueGeneratesValidationError()
    {
        Product product = new();
        Assert.IsFalse(product.Validate());
        Assert.IsTrue(product.Errors?.Count > 0);
    }

    /// <summary>
    /// Test to check if property with Required or Identity attributes and has a non-null value generates an validation error.
    /// </summary>
    [TestMethod]
    public void TestIfNonNullValueGeneratesNoValidationError()
    {
        Product product = new()
        {
            Name = "Test",
            ProductGroups =
            [
                new ProductGroup { Description = "Test" }
            ],
            Quantity = 1
        };

        Assert.IsTrue(product.Validate());
        Assert.AreEqual(0, product.Errors?.Count);
    }

    [TestMethod]
    public void TestIfProductsAreEqual()
    {
        // Arrange
        Guid productId = Guid.NewGuid();
        string name = "Test1";
        int quantity = 2;
        decimal price = 10.0m;

        Product product1 = new Product(productId, name, quantity, price);
        Product product2 = new Product(productId, name, quantity, price);

        // Act
        bool isEqual = product1.Equals(product2);

        // Assert
        Assert.IsTrue(isEqual);
    }

    [TestMethod]
    public void TestIfProductsWithoutIdentityAreNotEqual()
    {
        // Arrange
        Guid productId = Guid.NewGuid();
        string name = "Test1";
        int quantity = 2;
        decimal price = 10.0m;

        ProductWithoutIdentity product1 = new ProductWithoutIdentity(productId, name, quantity, price);
        ProductWithoutIdentity product2 = new ProductWithoutIdentity(productId, name, quantity, price);

        // Act
        bool isEqual = product1.Equals(product2);

        // Assert: without a saved identity, Equals is reference equality; values are compared by HasEqualValues.
        Assert.IsFalse(isEqual);
        Assert.IsTrue(product1.HasEqualValues(product2));
    }
}
