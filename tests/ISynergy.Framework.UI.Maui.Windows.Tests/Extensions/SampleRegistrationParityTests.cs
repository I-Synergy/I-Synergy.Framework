using ISynergy.Framework.UI.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Sample.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.UI.Maui.Extensions;

// The sample registers its views, windows and view models explicitly so that they survive trimming. This test fails
// when a sample view, window or view model is added without being registered: scanning finds it, the explicit list
// does not, and the trimmed app would then fail at run time.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class SampleRegistrationParityTests
{
    [TestMethod]
    [RequiresUnreferencedCode("Assembly scanning is the reference these tests compare against; it runs on the JIT only.")]
    public void RegisterSampleTypes_MatchesAssemblyScanning()
    {
        var assemblies = new[]
        {
            typeof(Sample.App).Assembly,
            typeof(Sample.Models.TestItem).Assembly
        };

        var scanned = assemblies.ToViewTypes()
            .Concat(assemblies.ToWindowTypes())
            .Concat(assemblies.ToViewModelTypes())
            .Distinct()
            .ToList();

        var services = new ServiceCollection();
        services.RegisterSampleTypes();

        var registered = services
            .Select(d => d.ImplementationType)
            .OfType<Type>()
            .Distinct()
            .ToList();

        var missing = scanned.Except(registered).Select(t => $"not registered: {t.FullName}");
        var extra = registered.Except(scanned).Select(t => $"registered but not scanned: {t.FullName}");

        Assert.IsNotEmpty(scanned, "Scanning found no sample types; the assemblies are wrong.");
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, missing.Concat(extra)));
    }
}
