using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Helpers;

[TestClass]
public class NullScopeTests
{
    [TestMethod]
    public void Instance_Accessed_ReturnsSameInstance()
    {
        var first = NullScope.Instance;
        var second = NullScope.Instance;

        Assert.AreSame(first, second);
    }

    [TestMethod]
    public void Dispose_CalledOnSharedInstance_KeepsInstanceUsable()
    {
        var scope = NullScope.Instance;

        scope.Dispose();

        Assert.AreSame(NullScope.Instance, scope);
    }
}
