using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.ComponentModel;

namespace ISynergy.Framework.UI.Controls;

/// <summary>
/// Class Window.
/// Implements the <see cref="Mvvm.Abstractions.IWindow" />
/// </summary>
/// <seealso cref="Mvvm.Abstractions.IWindow" />
[Bindable(true)]
[Lifetime(Lifetimes.Scoped)]
public partial class Window : ContentDialog, IWindow // NOSONAR - the dispose pattern is split across TFM #if branches
{
    private IViewModel? _viewModel;

    /// <summary>
    /// Gets or sets the viewmodel and data context for a view.
    /// </summary>
    /// <value>The data context.</value>
    public IViewModel ViewModel
    {
        get
        {
            if (_viewModel is not null)
                return _viewModel;

            if (DataContext is IViewModel viewModel)
                return viewModel;

            // Return null instead of throwing — DataContext can be null after cleanup.
            // Callers handle null gracefully via null checks.
            return null!;
        }
        set
        {
            _viewModel = value;
            DataContext = value;
        }
    }

    /// <summary>
    /// Releases the view model and the data context without disposing the view model.
    /// </summary>
    internal void ReleaseViewModel()
    {
        _viewModel = null;
        DataContext = null;
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    public Window()
    {
        CornerRadius = new CornerRadius(8);
    }

    /// <summary>
    /// Closes this instance.
    /// </summary>
    public Task CloseAsync()
    {
        Hide();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Gets the name of the descendant from.
    /// </summary>
    /// <param name="parent">The parent.</param>
    /// <param name="name">The name.</param>
    /// <returns>FrameworkElement.</returns>
    private static FrameworkElement? GetDescendantFromName(DependencyObject parent, string name)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);

        if (count < 1)
            return null;

        for (var i = 0; i < count; i++)
        {
            if (VisualTreeHelper.GetChild(parent, i) is FrameworkElement frameworkElement)
            {
                if (frameworkElement.Name == name)
                    return frameworkElement;

                if (GetDescendantFromName(frameworkElement, name) is FrameworkElement descendant)
                    return descendant;
            }
        }

        return null;
    }

    /// <summary>
    /// Shows the window as an asynchronous operation.
    /// </summary>
    /// <typeparam name="TEntity">The type of the entity.</typeparam>
    /// <returns><c>true</c> if the dialog was accepted or confirmed; otherwise, <c>false</c>.</returns>
    public async Task<bool> ShowAsync<TEntity>()
    {
        switch (await ShowAsync())
        {
            case ContentDialogResult.Primary:
                return true;
            case ContentDialogResult.Secondary:
                return false;
            default:
                if (ViewModel is IViewModelDialog<TEntity> dataContext && !dataContext.IsCancelled)
                {
                    return true;
                }

                return false;
        }
    }

    #region IDisposable
    // Dispose() calls Dispose(true)
#if WINDOWS
    // Dispose() calls Dispose(true)
    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
#else
    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    public new void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
        base.Dispose();
    }
#endif

#if IOS || MACCATALYST || ANDROID

    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected virtual new void Dispose(bool disposing)
    {
        if (disposing)
        {
            // DO NOT dispose ViewModel here.
            // The Window may be disposed by the DI scope after the dialog is shown
            // but before it is closed. Disposing the ViewModel prematurely clears its
            // Closed event, preventing the DialogService's close handler from firing.
            // The ViewModel lifecycle is managed by the DialogService close handler.
            // ViewModel?.Dispose();
        }

        // free native resources if there are any.

        base.Dispose(disposing);
    }
#else
    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        // DO NOT dispose ViewModel here.
        // The Window may be disposed by the DI scope after the dialog is shown
        // but before it is closed. Disposing the ViewModel prematurely clears its
        // Closed event, preventing the DialogService's close handler from firing.
        // The ViewModel lifecycle is managed by the DialogService close handler.
    }
#endif
    #endregion
}
