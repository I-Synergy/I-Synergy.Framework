using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// A view that is not a XAML control. It is registered by name to prove that registrations made at run time resolve.
/// </summary>
public sealed partial class SmokeView : IView
{
    /// <inheritdoc />
    public IViewModel ViewModel { get; set; } = null!;

    /// <inheritdoc />
    public bool IsEnabled { get; set; }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
