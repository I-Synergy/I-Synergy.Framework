using ISynergy.Framework.Globalization.Services;
using ISynergy.Framework.UI.Markup;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Xaml;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.UI.Maui.Markup;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class LocalizedStringsExtensionTests
{
    [TestMethod]
    public void ProvideValue_BindsTheLocalizedString() => WinUiTestHost.Run(() =>
    {
        const string key = "ISynergy_Test_Key";
        var binding = ((IMarkupExtension<BindingBase>)new LocalizedStringsExtension { Key = key }).ProvideValue(null!);
        var label = new Label();

        label.SetBinding(Label.TextProperty, binding);

        try
        {
            Assert.AreEqual(LanguageService.Default.GetString(key), label.Text);
        }
        finally
        {
            // The entry outlives this test; a label left bound would be notified by later refreshes without a dispatcher.
            label.RemoveBinding(Label.TextProperty);
        }
    });

    [TestMethod]
    public void Entry_IsSharedPerKey()
    {
        Assert.AreSame(LocalizedStringEntry.For("ISynergy_Shared"), LocalizedStringEntry.For("ISynergy_Shared"));
        Assert.AreNotSame(LocalizedStringEntry.For("ISynergy_Shared"), LocalizedStringEntry.For("ISynergy_Other"));
    }

    [TestMethod]
    public void Entry_RaisesValueChanged_WhenLocalizedStringsRefresh()
    {
        var entry = LocalizedStringEntry.For("ISynergy_Refresh");
        var raised = new System.Collections.Concurrent.ConcurrentQueue<string?>();
        entry.PropertyChanged += (_, e) => raised.Enqueue(e.PropertyName);

        LocalizedStrings.Default.Refresh();

        // LocalizedStrings.Default is process-wide, so other tests may also refresh it: require at least one
        // notification, and only ever for Value.
        Assert.IsNotEmpty(raised);
        Assert.IsTrue(raised.All(name => name == nameof(LocalizedStringEntry.Value)));
    }

    [TestMethod]
    public void Constructor_WithKey_SetsTheKey()
    {
        var extension = new LocalizedStringsExtension("ISynergy_Ctor_Key");

        Assert.AreEqual("ISynergy_Ctor_Key", extension.Key);
    }

    [TestMethod]
    public void ProvideValue_NonGenericMarkupExtension_ReturnsTheBinding() => WinUiTestHost.Run(() =>
    {
        const string key = "ISynergy_NonGeneric_Key";
        var value = ((IMarkupExtension)new LocalizedStringsExtension(key)).ProvideValue(null!);
        var label = new Label();

        label.SetBinding(Label.TextProperty, (BindingBase)value);

        try
        {
            Assert.AreEqual(LanguageService.Default.GetString(key), label.Text);
        }
        finally
        {
            label.RemoveBinding(Label.TextProperty);
        }
    });
}
