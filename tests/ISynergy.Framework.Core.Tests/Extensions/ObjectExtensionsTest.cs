using ISynergy.Framework.Core.Data.TestClasses;
using Microsoft.VisualStudio.TestPlatform.ObjectModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Class ObjectExtensionTests.
/// </summary>
[TestClass]
public class ObjectExtensionTests
{
    /// <summary>
    /// Defines the test method NonNullableTypeTest.
    /// </summary>
    /// <param name="type">The type.</param>
    [TestMethod]
    [DataRow(typeof(int))]
    [DataRow(typeof(bool))]
    public void NonNullableTypeTest(Type type)
    {
        Assert.IsFalse(type.IsNullableType());
    }

    /// <summary>
    /// Defines the test method NullableTypeTest.
    /// </summary>
    /// <param name="type">The type.</param>
    [TestMethod]
    [DataRow(typeof(string))]
    [DataRow(typeof(object))]
    [DataRow(typeof(Product))]
    public void NullableTypeTest(Type type)
    {
        Assert.IsTrue(type.IsNullableType());
    }

    [TestMethod]
    [RequiresUnreferencedCode("HasProperty looks up a property by name on the runtime type.")]
    public void HasProperty_ReturnsTrue_WhenPropertyExists()
    {
        var testObject = new Product();
        bool result = testObject.HasProperty(nameof(Product.Name));
        Assert.IsTrue(result);
    }

    [TestMethod]
    [RequiresUnreferencedCode("HasProperty looks up a property by name on the runtime type.")]
    public void HasProperty_ReturnsFalse_WhenPropertyDoesNotExist()
    {
        var testObject = new Product();
        bool result = testObject.HasProperty("NonExistingProperty");
        Assert.IsFalse(result);
    }
}
