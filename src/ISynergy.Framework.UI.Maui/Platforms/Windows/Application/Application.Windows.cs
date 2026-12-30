using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.UI.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Windowing;
using System.Runtime.InteropServices;

namespace ISynergy.Framework.UI;

// Closes open dialogs before the main window closes. MAUI keeps the WindowRootView of a modal page attached to the destroyed
// window, and its next layout pass crashes the application (dotnet/maui issue 42215). This file can go once every supported
// target framework uses a MAUI version with the fix.
public abstract partial class Application
{
    private const uint WM_CLOSE = 0x0010;

    private AppWindow? _closingAppWindow;
    private bool _isClosingDialogs;
    private bool _dialogsClosed;

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    partial void AttachWindowClosing(Microsoft.Maui.Controls.Window window) =>
        window.HandlerChanged += OnMainWindowHandlerChanged;

    partial void DetachWindowClosing(Microsoft.Maui.Controls.Window window)
    {
        window.HandlerChanged -= OnMainWindowHandlerChanged;
        DetachAppWindow();
    }

    private void DetachAppWindow()
    {
        if (_closingAppWindow is not null)
            _closingAppWindow.Closing -= OnAppWindowClosing;

        _closingAppWindow = null;
    }

    private void OnMainWindowHandlerChanged(object? sender, EventArgs e)
    {
        if (sender is not Microsoft.Maui.Controls.Window window)
            return;

        if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window nativeWindow)
        {
            // The native window is gone, so there is nothing left to unsubscribe from.
            _closingAppWindow = null;
            return;
        }

        DetachAppWindow();
        _dialogsClosed = false;
        _closingAppWindow = nativeWindow.GetAppWindow();
        _closingAppWindow.Closing += OnAppWindowClosing;
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        // Valid for one attempt only, also when another handler has cancelled that attempt.
        var dialogsClosed = _dialogsClosed;
        _dialogsClosed = false;

        if (args.Cancel || dialogsClosed)
            return;

        if (_isClosingDialogs)
        {
            args.Cancel = true;
            return;
        }

        if (_mainWindow is not { } window || window.Navigation.ModalStack.Count == 0)
            return;

        args.Cancel = true;
        CloseDialogsAndWindowAsync(window, Microsoft.UI.Win32Interop.GetWindowFromWindowId(sender.Id)).SafeFireAndForget();
    }

    private async Task CloseDialogsAndWindowAsync(Microsoft.Maui.Controls.Window window, nint hWnd)
    {
        _isClosingDialogs = true;

        try
        {
            if (!await window.CloseModalPagesAsync(_logger))
            {
                _logger.LogInformation("The main window stays open because a dialog did not close");
                return;
            }

            // WM_CLOSE raises AppWindow.Closing again, so the application's own handlers can still cancel. Window.Close does not.
            _dialogsClosed = true;

            if (!PostMessage(hWnd, WM_CLOSE, 0, 0))
            {
                _dialogsClosed = false;
                _logger.LogError("The main window could not be closed after its dialogs (error {ErrorCode})", Marshal.GetLastPInvokeError());
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error closing the dialogs of the main window");
        }
        finally
        {
            _isClosingDialogs = false;
        }
    }
}
