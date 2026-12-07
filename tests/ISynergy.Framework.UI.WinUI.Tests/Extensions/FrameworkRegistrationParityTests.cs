using ISynergy.Framework.UI.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.UI.WinUI.Tests.Extensions;

// The trim-safe ConfigureServices overload registers the framework's own types explicitly. It must stay identical to
// what assembly scanning registers for those assemblies, or built-in dialogs and views stop resolving when trimmed.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class FrameworkRegistrationParityTests
{
    // Concrete types are compared exactly. For abstractions only the registered service and its lifetime are compared:
    // when several types share one (IDialogViewModel), the first registration wins, and with scanning that depends on
    // assembly load order.
    private static List<string> Describe(IServiceCollection services) =>
        services.Select(d => d.ServiceType == d.ImplementationType
                ? $"{d.Lifetime} self {d.ServiceType}"
                : $"{d.Lifetime} service {d.ServiceType}")
            .Distinct().Order().ToList();

    [TestMethod]
    public void ExplicitRegistration_MatchesAssemblyScanning()
    {
        var scanned = new ServiceCollection();
#pragma warning disable IL2026 // Scanning is the reference this test compares against.
        scanned.RegisterAssemblies(
        [
            typeof(ISynergy.Framework.UI.SingleSelectionView).Assembly,
            typeof(ISynergy.Framework.UI.ViewModels.BladeHostViewModel).Assembly,
            typeof(ISynergy.Framework.Mvvm.ViewModels.ViewModel).Assembly
        ]);
#pragma warning restore IL2026

        var explicitly = new ServiceCollection();
        explicitly.RegisterHeadFrameworkTypes();

        var expected = Describe(scanned);
        var actual = Describe(explicitly);
        var differences = expected.Except(actual).Select(d => $"missing: {d}")
            .Concat(actual.Except(expected).Select(d => $"extra: {d}"));

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, differences));
    }
}
