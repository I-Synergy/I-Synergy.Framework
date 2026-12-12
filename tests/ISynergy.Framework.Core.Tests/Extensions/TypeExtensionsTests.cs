using ISynergy.Framework.Core.Data.TestClasses;
using ISynergy.Framework.Core.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Class TypeExtensionsTests.
/// </summary>
[TestClass]
public class TypeExtensionsTests
{
    /// <summary>
    /// Defines the test method BasicTypeActivatorTest.
    /// </summary>
    /// <param name="type">The type.</param>
    [TestMethod]
    [DataRow(typeof(string))]
    [DataRow(typeof(bool))]
    [DataRow(typeof(object))]
    [DataRow(typeof(Guid))]
    [DataRow(typeof(Product))]
    public void BasicTypeActivatorTest([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type type)
    {
        object result = TypeActivator.CreateInstance(type);
        Assert.IsNotNull(result);
    }

}
