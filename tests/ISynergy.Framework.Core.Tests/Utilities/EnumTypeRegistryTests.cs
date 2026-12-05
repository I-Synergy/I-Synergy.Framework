using ISynergy.Framework.Core.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Tests.Utilities;

[TestClass]
public class EnumTypeRegistryTests
{
    private enum FromValue { A }

    private enum Registered { A }

    private enum NeverRegistered { A }

    [TestMethod]
    public void Resolve_UsesTheValueType_WhenItIsTheNamedEnum()
    {
        Assert.AreEqual(typeof(FromValue), EnumTypeRegistry.Resolve(typeof(FromValue).FullName, typeof(FromValue)));
        Assert.AreEqual(typeof(FromValue), EnumTypeRegistry.Resolve(typeof(FromValue).AssemblyQualifiedName, typeof(FromValue)));
    }

    [TestMethod]
    public void Resolve_FindsRegisteredTypes_ByFullOrAssemblyQualifiedName()
    {
        EnumTypeRegistry.Register<Registered>();

        Assert.AreEqual(typeof(Registered), EnumTypeRegistry.Resolve(typeof(Registered).FullName));
        Assert.AreEqual(typeof(Registered), EnumTypeRegistry.Resolve(typeof(Registered).AssemblyQualifiedName, typeof(int)));
    }

    [TestMethod]
    public void Resolve_UnknownOrEmptyNames_ReturnNull()
    {
        Assert.IsNull(EnumTypeRegistry.Resolve(typeof(NeverRegistered).FullName));
        Assert.IsNull(EnumTypeRegistry.Resolve(typeof(NeverRegistered).FullName, typeof(FromValue)));
        Assert.IsNull(EnumTypeRegistry.Resolve(null));
        Assert.IsNull(EnumTypeRegistry.Resolve("  "));
    }

    [TestMethod]
    public void Resolve_Themes_IsRegisteredByDefault()
    {
        Assert.AreEqual(typeof(ISynergy.Framework.Core.Enumerations.Themes), EnumTypeRegistry.Resolve(typeof(ISynergy.Framework.Core.Enumerations.Themes).FullName));
    }
}
