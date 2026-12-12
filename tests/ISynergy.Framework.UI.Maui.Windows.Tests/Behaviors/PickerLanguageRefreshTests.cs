using ISynergy.Framework.Globalization.Services;
using ISynergy.Framework.UI.Behaviors;
using Microsoft.Maui.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;

namespace ISynergy.Framework.UI.Maui.Behaviors;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class PickerLanguageRefreshTests
{
    private static readonly string[] TwoItems = ["A", "B"];

    private static string _language = "en";
    private static int _conversions;

    /// <summary>Converts an item to a title in the current test language, like a localized converter does.</summary>
    private sealed class LanguageConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            _conversions++;
            return $"{value}-{_language}";
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    private static Picker CreatePicker(int selectedIndex = 1)
    {
        _language = "en";

        var picker = new Picker
        {
            ItemsSource = new[] { "A", "B", "C" },
            ItemDisplayBinding = new Binding(".", converter: new LanguageConverter()),
        };
        picker.SelectedIndex = selectedIndex;
        return picker;
    }

    [TestMethod]
    public void IsEnabled_DefaultsToFalse_AndCanBeSet() => WinUiTestHost.Run(() =>
    {
        var picker = new Picker();

        Assert.IsFalse(PickerLanguageRefresh.GetIsEnabled(picker));

        PickerLanguageRefresh.SetIsEnabled(picker, true);
        Assert.IsTrue(PickerLanguageRefresh.GetIsEnabled(picker));

        PickerLanguageRefresh.SetIsEnabled(picker, false);
        Assert.IsFalse(PickerLanguageRefresh.GetIsEnabled(picker));
    });

    [TestMethod]
    public void IsEnabled_OnANonPicker_IsIgnored() => WinUiTestHost.Run(() =>
    {
        var label = new Label();

        PickerLanguageRefresh.SetIsEnabled(label, true);

        Assert.IsTrue(PickerLanguageRefresh.GetIsEnabled(label));
    });

    [TestMethod]
    public void Refresh_RebuildsTheItemTitles_AndKeepsTheSelectedIndex() => WinUiTestHost.Run(() =>
    {
        var picker = CreatePicker();
        var binding = picker.ItemDisplayBinding;
        Assert.AreEqual("B-en", picker.Items[1]);

        _language = "nl";
        PickerLanguageRefresh.Refresh(picker);

        Assert.AreEqual("B-nl", picker.Items[1]);
        Assert.AreEqual(1, picker.SelectedIndex);
        Assert.AreSame(binding, picker.ItemDisplayBinding);
    });

    [TestMethod]
    public void Refresh_WithoutADisplayBinding_DoesNothing() => WinUiTestHost.Run(() =>
    {
        var picker = new Picker { ItemsSource = TwoItems };
        picker.SelectedIndex = 1;

        PickerLanguageRefresh.Refresh(picker);

        Assert.IsNull(picker.ItemDisplayBinding);
        Assert.AreEqual(1, picker.SelectedIndex);
    });

    [TestMethod]
    public void Refresh_WithNoSelection_KeepsTheSelectionEmpty() => WinUiTestHost.Run(() =>
    {
        var picker = CreatePicker(selectedIndex: -1);

        _language = "nl";
        PickerLanguageRefresh.Refresh(picker);

        Assert.AreEqual("A-nl", picker.Items[0]);
        Assert.AreEqual(-1, picker.SelectedIndex);
    });

    [TestMethod]
    public void Attach_RebuildsTheTitlesWhenTheLocalizedStringsRefresh() => WinUiTestHost.Run(() =>
    {
        var picker = CreatePicker();
        PickerLanguageRefresh.Attach(picker);

        try
        {
            _language = "nl";
            LocalizedStrings.Default.Refresh();

            Assert.AreEqual("A-nl", picker.Items[0]);
            Assert.AreEqual(1, picker.SelectedIndex);
        }
        finally
        {
            PickerLanguageRefresh.Detach(picker);
        }
    });

    [TestMethod]
    public void Attach_CalledTwice_SubscribesOnce() => WinUiTestHost.Run(() =>
    {
        var once = CreatePicker();
        PickerLanguageRefresh.Attach(once);
        var twice = CreatePicker();
        PickerLanguageRefresh.Attach(twice);
        PickerLanguageRefresh.Attach(twice);

        try
        {
            _conversions = 0;
            LocalizedStrings.Default.Refresh();
            var both = _conversions;

            PickerLanguageRefresh.Detach(once);
            _conversions = 0;
            LocalizedStrings.Default.Refresh();

            // The doubly attached picker converts the same number of titles as the singly attached one.
            Assert.AreEqual(both / 2, _conversions);
        }
        finally
        {
            PickerLanguageRefresh.Detach(once);
            PickerLanguageRefresh.Detach(twice);
        }
    });

    [TestMethod]
    public void Detach_StopsTheRefreshOnLanguageChange() => WinUiTestHost.Run(() =>
    {
        var picker = CreatePicker();
        PickerLanguageRefresh.Attach(picker);
        PickerLanguageRefresh.Detach(picker);

        _language = "nl";
        LocalizedStrings.Default.Refresh();

        Assert.AreEqual("A-en", picker.Items[0]);
    });

    [TestMethod]
    public void Detach_WithoutAttach_DoesNothing() => WinUiTestHost.Run(() =>
    {
        var picker = CreatePicker();

        PickerLanguageRefresh.Detach(picker);

        Assert.AreEqual("A-en", picker.Items[0]);
    });

    [TestMethod]
    public void OnLoaded_AndOnUnloaded_AttachAndDetach() => WinUiTestHost.Run(() =>
    {
        var picker = CreatePicker();

        PickerLanguageRefresh.OnLoaded(picker, EventArgs.Empty);
        _language = "nl";
        LocalizedStrings.Default.Refresh();
        Assert.AreEqual("A-nl", picker.Items[0]);

        PickerLanguageRefresh.OnUnloaded(picker, EventArgs.Empty);
        _language = "fr";
        LocalizedStrings.Default.Refresh();
        Assert.AreEqual("A-nl", picker.Items[0]);
    });

    [TestMethod]
    public void OnLoaded_AndOnUnloaded_IgnoreANonPickerSender() => WinUiTestHost.Run(() =>
    {
        PickerLanguageRefresh.OnLoaded(new Label(), EventArgs.Empty);
        PickerLanguageRefresh.OnUnloaded(null, EventArgs.Empty);
    });

    [TestMethod]
    public void IsEnabled_OnAPicker_WiresTheLoadedAndUnloadedHandlers() => WinUiTestHost.Run(() =>
    {
        var picker = CreatePicker();

        PickerLanguageRefresh.SetIsEnabled(picker, true);
        PickerLanguageRefresh.SetIsEnabled(picker, false);

        // Turning it off detaches: a refresh no longer changes the titles.
        _language = "nl";
        LocalizedStrings.Default.Refresh();
        Assert.AreEqual("A-en", picker.Items[0]);
    });
}
