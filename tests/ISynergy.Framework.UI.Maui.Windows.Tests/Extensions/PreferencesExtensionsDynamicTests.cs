using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using Microsoft.Maui.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.UI.Maui.Extensions;

// The reflection-based overloads are for applications that do not trim; the smoke tests cover the JsonTypeInfo overloads.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class PreferencesExtensionsDynamicTests
{
    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based SetObject and GetObject overloads.")]
    [RequiresDynamicCode("Calls the reflection-based SetObject and GetObject overloads.")]
    public void SetObject_ThenGetObject_RoundTripsTheObject()
    {
        IPreferences store = new SmokePreferencesStore();

        store.SetObject("preferences", new SmokePreferences { Language = "nl-NL", IsFullscreen = true, Decimals = 3 });
        var loaded = store.GetObject<SmokePreferences>("preferences");

        Assert.IsNotNull(loaded);
        Assert.AreEqual("nl-NL", loaded.Language);
        Assert.IsTrue(loaded.IsFullscreen);
        Assert.AreEqual(3, loaded.Decimals);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based GetObject overload.")]
    [RequiresDynamicCode("Calls the reflection-based GetObject overload.")]
    public void GetObject_MissingKey_ReturnsTheDefaultValue()
    {
        IPreferences store = new SmokePreferencesStore();
        var fallback = new SmokePreferences { Language = "fr-FR" };

        var loaded = store.GetObject("absent", fallback);

        Assert.AreSame(fallback, loaded);
    }

    [TestMethod]
    [RequiresUnreferencedCode("Calls the reflection-based SetObject and GetObject overloads.")]
    [RequiresDynamicCode("Calls the reflection-based SetObject and GetObject overloads.")]
    public void SetObject_NullObject_StoresNothingSoGetObjectReturnsTheDefault()
    {
        IPreferences store = new SmokePreferencesStore();

        store.SetObject<SmokePreferences>("preferences", null);

        Assert.IsNull(store.GetObject<SmokePreferences>("preferences"));
    }
}
