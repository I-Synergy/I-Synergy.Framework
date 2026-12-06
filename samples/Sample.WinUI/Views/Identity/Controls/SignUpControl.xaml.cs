using Microsoft.UI.Xaml.Controls;
using Sample.ViewModels;

namespace Sample.Views.Identity.Controls;

/// <summary>
/// Class SignUpControl. This class cannot be inherited.
/// Implements the <see cref="UserControl" />
/// Implements the <see cref="Microsoft.UI.Xaml.Markup.IComponentConnector" />
/// </summary>
/// <seealso cref="UserControl" />
/// <seealso cref="Microsoft.UI.Xaml.Markup.IComponentConnector" />
public sealed partial class SignUpControl : UserControl
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private AuthenticationViewModel? Vm => DataContext as AuthenticationViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="SignUpControl"/> class.
    /// </summary>
    public SignUpControl()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
