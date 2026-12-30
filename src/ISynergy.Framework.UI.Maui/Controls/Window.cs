using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;

namespace ISynergy.Framework.UI.Controls;

[Lifetime(Lifetimes.Scoped)]
public partial class Window : ContentPage, IWindow
{
    public IViewModel ViewModel
    {
        get
        {
            if (BindingContext is IViewModel viewModel)
                return viewModel;

            return default!;
        }
        set
        {
            if (BindingContext is IViewModel oldVm)
                oldVm.Closed -= OnViewModelClosed;

            BindingContext = value;

            if (value is not null)
                value.Closed += OnViewModelClosed;

            this.SetBinding(View.TitleProperty, static (IViewModel viewModel) => viewModel.Title, BindingMode.OneWay);
        }
    }

    private bool _isViewModelClosed;

    private void OnViewModelClosed(object? sender, EventArgs e)
    {
        _isViewModelClosed = true;

        // Break the BindingContext reference immediately to allow the ViewModel
        // to be GC'd. Setting BindingContext to null causes all child bindings
        // to resolve to null, which is safe.
        //
        // Do NOT detach Content here — it runs synchronously while MAUI's
        // PopModalAsync is still in-flight, and the visual tree detach can
        // trigger FireAndForget tasks that complete after the DI scope (which
        // holds this page's ViewModel) is disposed by the Closed handler.
        // Content detach is handled later in Dispose() as a safety net.
        BindingContext = null;
    }

    public Window()
    {
        // In the light theme the page behind the dialog is dimmed, so that the light dialog stands out. The brush is
        // translucent on purpose: on Windows, MAUI keeps the page behind a modal only when the modal has a background.
        this.SetAppTheme<Brush>(
            BackgroundProperty,
            new SolidColorBrush(Color.FromRgba(0f, 0f, 0f, 0.2f)),
            new SolidColorBrush(Colors.Transparent));
    }

    /// <inheritdoc />
    protected override void OnBindingContextChanged()
    {
#if WINDOWS
        if (BindingContext is null)
            DisableLists();
#endif
        // The base passes the new binding context on to the content.
        base.OnBindingContextChanged();
    }

#if WINDOWS
    /// <summary>
    /// Disables the lists of a closing dialog, so that none of their items gets the focus while they are reset.
    /// </summary>
    /// <remarks>
    /// Clearing the binding context resets the items of a list. During that reset WinUI can give the focus to one of the
    /// items, even when it was on a button, and MAUI scrolls to the focused item. That forces a layout in the middle of
    /// the collection change, which WinUI answers with an exception that ends the application.
    /// </remarks>
    private void DisableLists()
    {
        foreach (var list in ((IVisualTreeElement)this).GetVisualTreeDescendants().OfType<ItemsView>())
        {
            if (list.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Control platformList)
                platformList.IsEnabled = false;
        }
    }
#endif

    /// <summary>
    /// When the dialog window appears, automatically inherits the <see cref="FlowDirection"/>
    /// from the application's main <see cref="Microsoft.Maui.Controls.Window"/>.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();

        if (Application.Current?.Windows.Count > 0)
        {
            var mainWindow = Application.Current.Windows[0];
            if (mainWindow.FlowDirection != FlowDirection.MatchParent)
            {
                FlowDirection = mainWindow.FlowDirection;
            }
        }
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);

        // Another dialog or modal page opened on top of this one; this dialog is still open below it.
        if (Navigation.ModalStack.Contains(this))
            return;

        if (!_isViewModelClosed && ViewModel is { IsDisposed: false } vm)
            _ = vm.CloseAsync();

        // Always clear BindingContext when navigating away — releases the
        // ViewModel reference even if CloseAsync was already called through
        // another path (e.g. platform-initiated dismissal).
        if (BindingContext is not null)
            BindingContext = null;
    }

    protected override bool OnBackButtonPressed()
    {
        if (ViewModel is { IsDisposed: false } vm)
        {
            _ = vm.CloseAsync();
            return true;
        }
        return base.OnBackButtonPressed();
    }

    #region IDisposable
    // Dispose() calls Dispose(true)
    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    // The bulk of the clean-up code is implemented in Dispose(bool)
    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Detach the visual tree and clear BindingContext to break all reference
            // chains to the ViewModel. Only detach Content when the handler is still
            // connected — during app shutdown the handler is already disconnected and
            // MAUI handles cleanup natively. Setting Content to null during shutdown
            // can trigger FireAndForget tasks that fail when the DI container has
            // already been disposed.
            BindingContext = null;

            if (Handler is not null)
                Content = null;
        }
    }

    public Task CloseAsync() => throw new NotSupportedException("Close is not supported on the .Net Maui platform.");
    #endregion
}
