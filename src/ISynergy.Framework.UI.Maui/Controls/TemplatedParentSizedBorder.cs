namespace ISynergy.Framework.UI.Controls;

/// <summary>
/// The root border of a control template, sized like the control that the template is applied to.
/// </summary>
/// <remarks>
/// Replaces <c>{TemplateBinding}</c> on the six size properties. <c>TemplateBinding</c>, and a XAML binding to
/// <c>RelativeSource TemplatedParent</c>, are emitted as string-path bindings, which the trimmer cannot analyse. The
/// typed bindings declared here are compiled.
/// </remarks>
internal sealed partial class TemplatedParentSizedBorder : Border
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TemplatedParentSizedBorder"/> class.
    /// </summary>
    public TemplatedParentSizedBorder()
    {
        var parent = RelativeBindingSource.TemplatedParent;

        this.SetBinding(HeightRequestProperty, static (ContentView view) => view.HeightRequest, BindingMode.OneWay, source: parent);
        this.SetBinding(WidthRequestProperty, static (ContentView view) => view.WidthRequest, BindingMode.OneWay, source: parent);
        this.SetBinding(MaximumHeightRequestProperty, static (ContentView view) => view.MaximumHeightRequest, BindingMode.OneWay, source: parent);
        this.SetBinding(MaximumWidthRequestProperty, static (ContentView view) => view.MaximumWidthRequest, BindingMode.OneWay, source: parent);
        this.SetBinding(MinimumHeightRequestProperty, static (ContentView view) => view.MinimumHeightRequest, BindingMode.OneWay, source: parent);
        this.SetBinding(MinimumWidthRequestProperty, static (ContentView view) => view.MinimumWidthRequest, BindingMode.OneWay, source: parent);
    }
}
