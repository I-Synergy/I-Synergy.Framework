# MAUI: closing the main window while a dialog is open

## Problem

On Windows the app crashes with an unhandled `ArgumentException` in `WindowRootView.UpdateTitleBarContentSize` when the main window is closed while a modal page (dialog) is open.

Cause, read from the decompiled MAUI 11.0.20 assemblies: a modal page gets its own `NavigationRootManager` and `WindowRootView`, and both share the window's title bar. `WindowHandler.DisconnectHandler` disconnects only the root of the window itself. The root of the modal keeps its `AppWindowId`, and its `LayoutUpdated` handler calls `InputNonClientPointerSource.GetForWindowId` for a window that no longer exists.

## Approach

1. `Extensions/WindowExtensions.cs` (new, internal, all heads): `CloseModalPagesAsync` closes the modal stack of a window from top to bottom.
   - A dialog (`Controls.Window` with a view model that is not disposed) closes through `IViewModel.CloseAsync`, so its handlers and scope clean-up run as usual. Wait for `Window.ModalPopped` of that page, with a timeout.
   - If the page is still on the stack after `CloseAsync` returned, the view model refused to close: return `false`.
   - Any other modal page, and a dialog whose `CloseAsync` throws, is popped directly without animation. Failures are logged and never block closing.
2. `Application` becomes `partial`. `CreateWindow` registers a platform hook; only Windows implements it (`Platforms/Windows/Application/Application.Windows.cs`).
   - `AppWindow.Closing` with open modals: cancel, close the modals, then post `WM_CLOSE`, so handlers of the application still get their own `Closing` event and can veto.
   - A refused dialog keeps the window open.
3. After `Window.Destroying` of the main window, the three exception handlers of `Application` log the exception and no longer show a message. `CreateWindow` resets this.
4. `DialogService`: `Windows[0]` becomes `Windows.FirstOrDefault()` in `HandleViewModelClosedAsync` and `PushDialogModalAsync`. `Windows[0]` throws on an empty list, so the existing fallback was never reached.

Reused: `Controls.Window`, `AppWindowExtensions.GetAppWindow`, `SafeFireAndForget`, `TestMauiApplication`, `WinUiTestHost`.

## Limits

- `AppWindow.Closing` is raised only when the user closes the window. `Application.CloseWindow` and `Window.Close` from code do not raise it.
- The cause itself is a .NET MAUI bug. According to the Budgets project it is dotnet/maui issue 42215, fixed by pull request 42239 and probably released in 11.0.40. Step 2 can be removed once every supported target framework (also `net10.0`) uses a MAUI version with that fix. Steps 3 and 4 stay.
- Keep clear of pull request 218 (`Generic.xaml`, constructor of `Controls/Window.cs`, `DialogTemplateTests.cs`).
