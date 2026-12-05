using ISynergy.Framework.Core.Data.TestClasses;
using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.Core.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Class EnumExtensionsTests.
/// </summary>
[TestClass]
public class EnumExtensionsTests
{
    /// <summary>
    /// Enum that no test registers, so its <see cref="Enum"/>-typed description must fall back to the member name.
    /// </summary>
    private enum UndeclaredProductTypes
    {
        [ISynergy.Framework.Core.Attributes.DescriptionAttribute("Undeclared description")]
        Type1,
    }

    /// <summary>
    /// Defines the test method GetDescriptionTest.
    /// </summary>
    [TestMethod]
    public void GetDescription_TypedValue_ReturnsAttributeText()
    {
        Assert.AreEqual("Description1", ProductTypes.Type1.GetDescription());
        Assert.AreEqual("Description2", ProductTypes.Type2.GetDescription());
        Assert.AreEqual("Description3", ProductTypes.Type3.GetDescription());
    }

    /// <summary>
    /// Defines the test method GetDescriptionTest.
    /// </summary>
    [TestMethod]
    public void GetLocalizedDescription_TypedValue_ReturnsAttributeText()
    {
        Assert.AreEqual("Type1", ProductTypes.Type1.GetLocalizedDescription());
        Assert.AreEqual("Type2", ProductTypes.Type2.GetLocalizedDescription());
        Assert.AreEqual("Type3", ProductTypes.Type3.GetLocalizedDescription());
    }

    [TestMethod]
    public void GetDescription_TypedValueWithoutRegistration_ReturnsAttributeText()
    {
        Assert.AreEqual("Undeclared description", UndeclaredProductTypes.Type1.GetDescription());
    }

    [TestMethod]
    public void GetDescription_EnumTypedUnregistered_ReturnsMemberName()
    {
        Enum value = UndeclaredProductTypes.Type1;

        Assert.AreEqual("Type1", value.GetDescription());
    }

    [TestMethod]
    public void TryGetDescription_EnumTypedUnregistered_ReturnsFalseWithMemberName()
    {
        Enum value = UndeclaredProductTypes.Type1;

        var found = value.TryGetDescription(out var description);

        Assert.IsFalse(found);
        Assert.AreEqual("Type1", description);
    }

    [TestMethod]
    public void GetDescription_EnumTypedRegistered_ReturnsAttributeText()
    {
        EnumTypeRegistry.Register<ProductTypes>();
        Enum value = ProductTypes.Type2;

        Assert.AreEqual("Description2", value.GetDescription());
    }

    [TestMethod]
    public void TryGetDescription_EnumTypedRegistered_ReturnsTrueWithAttributeText()
    {
        EnumTypeRegistry.Register<ProductTypes>();
        Enum value = ProductTypes.Type3;

        var found = value.TryGetDescription(out var description);

        Assert.IsTrue(found);
        Assert.AreEqual("Description3", description);
    }

    [TestMethod]
    public void GetDescription_EnumTypedRegisteredUnknownValue_ReturnsToString()
    {
        EnumTypeRegistry.Register<ProductTypes>();
        Enum value = (ProductTypes)7;

        Assert.AreEqual("7", value.GetDescription());
    }

    [TestMethod]
    public void GetLocalizedDescription_EnumTypedUnregistered_ReturnsMemberName()
    {
        Enum value = UndeclaredProductTypes.Type1;

        Assert.AreEqual("Type1", value.GetLocalizedDescription());
    }

    [TestMethod]
    public void GetLocalizedDescription_EnumTypedRegistered_ReturnsAttributeText()
    {
        // Themes is registered by the framework; its default member carries "System", not its name.
        Enum value = Themes.Default;

        Assert.AreEqual("System", value.GetLocalizedDescription());
        Assert.AreEqual("System", Themes.Default.GetLocalizedDescription());
    }

    [TestMethod]
    public void TryGetLocalizedDescription_EnumTypedUnregistered_ReturnsFalseWithMemberName()
    {
        Enum value = UndeclaredProductTypes.Type1;

        var found = value.TryGetLocalizedDescription(out var description);

        Assert.IsFalse(found);
        Assert.AreEqual("Type1", description);
    }

    [TestMethod]
    public void TryGetDescription_NullValue_ThrowsArgumentNullException()
    {
        Enum value = null!;

        Assert.ThrowsExactly<ArgumentNullException>(() => value.TryGetDescription(out _));
    }

    [TestMethod]
    public void ToList_EnumType_ReturnsAllValues()
    {
        System.Collections.Generic.List<System.Enum> list = typeof(TestEnum).ToList();
        Assert.HasCount(4, list);
    }
}
