namespace ISynergy.Framework.UI.Maui;

/// <summary>
/// A MAUI application with one window and no platform handlers. Constructing it makes <see cref="Microsoft.Maui.Controls.Application.Current"/> and
/// its window list available, so services that read the root page can run headless; dispose it to clear them again.
/// Construct it on the WinUI test thread.
/// </summary>
internal sealed partial class TestMauiApplication : Microsoft.Maui.Controls.Application, IDisposable
{
    private readonly Page _root;

    public TestMauiApplication(Page root)
    {
        _root = root;
        ((IApplication)this).CreateWindow(null);
    }

    protected override Microsoft.Maui.Controls.Window CreateWindow(IActivationState? activationState) => new(_root);

    public void Dispose() => Current = null;
}
