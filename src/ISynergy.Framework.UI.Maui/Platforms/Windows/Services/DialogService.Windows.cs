using ISynergy.Framework.Mvvm.Enumerations;
using Microsoft.Maui.Controls.Platform;
using System.Diagnostics;
using ContentDialogButton = Microsoft.UI.Xaml.Controls.ContentDialogButton;
using ContentDialogResult = Microsoft.UI.Xaml.Controls.ContentDialogResult;

namespace ISynergy.Framework.UI.Services;

/// <summary>
/// Windows-specific half of <see cref="DialogService"/>: writes notification fallbacks to the
/// application event log so they show up in Event Viewer and monitoring, and shows questions that
/// have a default answer.
/// </summary>
public partial class DialogService
{
    /// <inheritdoc />
    static partial void WritePlatformEventLog(string message, string title, ref bool handled)
    {
        try
        {
            using var eventLog = new EventLog("Application");
            eventLog.Source = "MAUI DialogService";
            eventLog.WriteEntry($"{title}: {message}", EventLogEntryType.Warning);
            handled = true;
        }
        catch
        {
            handled = false;
        }
    }

    /// <summary>
    /// Shows a question with a default answer. Apart from the default button this matches the dialog that MAUI
    /// creates for <c>DisplayAlertAsync</c>: same control, theme, reading direction and button order.
    /// </summary>
    private static async Task<bool> ShowPlatformQuestionAsync(Page page, string title, string message, string accept, string cancel, MessageBoxResults defaultResult)
    {
        if (page.Window?.Handler?.PlatformView is not Microsoft.UI.Xaml.Window { Content: Microsoft.UI.Xaml.FrameworkElement root })
            throw new InvalidOperationException("The native window is not available for dialog display");

        var dialog = new AlertDialog
        {
            Title = title ?? string.Empty,
            Content = message,
            PrimaryButtonText = accept,
            SecondaryButtonText = cancel,
            DefaultButton = GetDefaultButton(defaultResult),
            VerticalScrollBarVisibility = Microsoft.UI.Xaml.Controls.ScrollBarVisibility.Auto,
            RequestedTheme = root.RequestedTheme,
            FlowDirection = ((IVisualElementController)page).EffectiveFlowDirection.HasFlag(EffectiveFlowDirection.RightToLeft)
                ? Microsoft.UI.Xaml.FlowDirection.RightToLeft
                : Microsoft.UI.Xaml.FlowDirection.LeftToRight,
            XamlRoot = root.XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>
    /// Gets the button that gives the default answer: the first one accepts, the second one declines.
    /// </summary>
    internal static ContentDialogButton GetDefaultButton(MessageBoxResults defaultResult) =>
        defaultResult switch
        {
            MessageBoxResults.OK or MessageBoxResults.Yes => ContentDialogButton.Primary,
            MessageBoxResults.No or MessageBoxResults.Cancel => ContentDialogButton.Secondary,
            _ => ContentDialogButton.None
        };
}
