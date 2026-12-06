using ISynergy.Framework.Mvvm.Abstractions;
using Sample.ViewModels;

namespace Sample.Views;

/// <summary>
/// An empty page that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class AuthenticationView : IView
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private AuthenticationViewModel? Vm => DataContext as AuthenticationViewModel;

    public AuthenticationView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
