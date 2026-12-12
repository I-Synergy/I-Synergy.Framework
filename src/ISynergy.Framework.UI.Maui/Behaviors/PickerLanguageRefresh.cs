using ISynergy.Framework.Globalization.Services;

namespace ISynergy.Framework.UI.Behaviors;

/// <summary>
/// Attached behavior that rebuilds the item titles of a <see cref="Picker"/> when the language changes.
/// </summary>
/// <remarks>
/// A <see cref="Picker"/> computes its item titles when its items are set, so titles produced by a
/// localized converter in <see cref="Picker.ItemDisplayBinding"/> stay in the old language after a runtime
/// language change. Setting <c>PickerLanguageRefresh.IsEnabled="True"</c> reassigns the display binding on
/// <see cref="LocalizedStrings.Changed"/> and when the picker is loaded, keeping the selected index.
/// </remarks>
public static class PickerLanguageRefresh
{
    public static readonly BindableProperty IsEnabledProperty =
        BindableProperty.CreateAttached(
            "IsEnabled",
            typeof(bool),
            typeof(PickerLanguageRefresh),
            false,
            propertyChanged: OnIsEnabledChanged);

    public static bool GetIsEnabled(BindableObject view) => (bool)view.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(BindableObject view, bool value) => view.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not Picker picker)
            return;

        picker.Loaded -= OnLoaded;
        picker.Unloaded -= OnUnloaded;

        if ((bool)newValue)
        {
            picker.Loaded += OnLoaded;
            picker.Unloaded += OnUnloaded;

            if (picker.IsLoaded)
                Attach(picker);
        }
        else
        {
            Detach(picker);
        }
    }

    internal static void OnLoaded(object? sender, EventArgs e)
    {
        if (sender is Picker picker)
            Attach(picker);
    }

    internal static void OnUnloaded(object? sender, EventArgs e)
    {
        if (sender is Picker picker)
            Detach(picker);
    }

    internal static void Attach(Picker picker)
    {
        // Titles may be stale from before the picker was loaded.
        Refresh(picker);

        // Avoid double subscription when Loaded fires again.
        Detach(picker);
        var handler = new Handler(picker);
        LocalizedStrings.Default.Changed += handler.OnChanged;
        picker.SetValue(HandlerProperty, handler);
    }

    internal static void Detach(Picker picker)
    {
        if (picker.GetValue(HandlerProperty) is Handler handler)
        {
            LocalizedStrings.Default.Changed -= handler.OnChanged;
            picker.ClearValue(HandlerProperty);
        }
    }

    private static readonly BindableProperty HandlerProperty =
        BindableProperty.CreateAttached(
            "Handler",
            typeof(Handler),
            typeof(PickerLanguageRefresh),
            null);

    internal static void Refresh(Picker picker)
    {
        var binding = picker.ItemDisplayBinding;
        if (binding is null)
            return;

        var selectedIndex = picker.SelectedIndex;

        // Reassigning the binding makes the picker recompute its item titles.
        picker.ItemDisplayBinding = null;
        picker.ItemDisplayBinding = binding;

        if (selectedIndex >= 0 && picker.SelectedIndex != selectedIndex)
            picker.SelectedIndex = selectedIndex;
    }

    private sealed class Handler(Picker picker)
    {
        private readonly WeakReference<Picker> _picker = new(picker);

        public void OnChanged(object? sender, EventArgs e)
        {
            if (!_picker.TryGetTarget(out var target))
            {
                LocalizedStrings.Default.Changed -= OnChanged;
                return;
            }

            if (target.Dispatcher.IsDispatchRequired)
                target.Dispatcher.Dispatch(() => Refresh(target));
            else
                Refresh(target);
        }
    }
}
