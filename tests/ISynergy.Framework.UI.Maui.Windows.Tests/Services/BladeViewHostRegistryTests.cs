using ISynergy.Framework.UI.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.UI.Maui.Services;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class BladeViewHostRegistryTests
{
    [TestMethod]
    public void IsHostAttached_NothingRegistered_IsFalse()
    {
        var registry = new BladeViewHostRegistry();

        Assert.IsFalse(registry.IsHostAttached);
    }

    [TestMethod]
    public void IsHostAttached_HostRegistered_IsTrue()
    {
        var registry = new BladeViewHostRegistry();
        var host = new object();

        registry.Register(host);

        Assert.IsTrue(registry.IsHostAttached);
        GC.KeepAlive(host);
    }

    [TestMethod]
    public void Register_SameHostTwice_NeedsOnlyOneUnregister()
    {
        var registry = new BladeViewHostRegistry();
        var host = new object();

        registry.Register(host);
        registry.Register(host);
        registry.Unregister(host);

        Assert.IsFalse(registry.IsHostAttached);
    }

    [TestMethod]
    public void Register_NullHost_ThrowsArgumentNullException()
    {
        var registry = new BladeViewHostRegistry();

        Assert.ThrowsExactly<ArgumentNullException>(() => registry.Register(null!));
    }

    [TestMethod]
    public void Unregister_OneOfTwoHosts_KeepsTheOtherAttached()
    {
        var registry = new BladeViewHostRegistry();
        var first = new object();
        var second = new object();
        registry.Register(first);
        registry.Register(second);

        registry.Unregister(first);

        Assert.IsTrue(registry.IsHostAttached);
        GC.KeepAlive(second);
    }

    [TestMethod]
    public void Unregister_NullHost_DoesNotAffectRegisteredHosts()
    {
        var registry = new BladeViewHostRegistry();
        var host = new object();
        registry.Register(host);

        registry.Unregister(null!);

        Assert.IsTrue(registry.IsHostAttached);
        GC.KeepAlive(host);
    }

    [TestMethod]
    public void IsHostAttached_HostCollected_BecomesFalse()
    {
        var registry = new BladeViewHostRegistry();
        RegisterTemporaryHost(registry);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(registry.IsHostAttached);
    }

    // Kept out of line so the host is unreachable once the call returns.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void RegisterTemporaryHost(BladeViewHostRegistry registry) => registry.Register(new object());
}
