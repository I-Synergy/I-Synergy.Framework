using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;
using ISynergy.Framework.Notifications.Enumerations;
using Microsoft.Maui;
using Microsoft.Maui.Accessibility;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using System.Globalization;
using NavigationPage = Microsoft.Maui.Controls.NavigationPage;
using ScrollView = Microsoft.Maui.Controls.ScrollView;

namespace ISynergy.Framework.Notifications.Maui.Pages;

/// <summary>
/// The pop-up with a notification. Its accent is the colour <c>Primary</c> of the application, with the text colour
/// <c>PrimaryForeground</c> on it; an application without these colours gets neutral ones.
/// </summary>
internal sealed partial class NotificationPage : ContentPage
{
    private const double CardWidth = 480;
    private const double TouchHeight = 44;

    private readonly TaskCompletionSource<NotificationResults> _answer = new();
    private readonly NotificationPrompt _prompt;
    private readonly Func<Uri, Task<bool>> _open;
    private readonly FlexLayout _buttons;
    private readonly Color _accent = FindColor("Primary", Color.FromArgb("#2F5BD7"));
    private readonly Color _onAccent = FindColor("PrimaryForeground", Colors.White);

    /// <summary>
    /// Creates the pop-up.
    /// </summary>
    /// <param name="prompt">The notification.</param>
    /// <param name="open">Opens the page of the extra button, and tells whether that worked.</param>
    public NotificationPage(NotificationPrompt prompt, Func<Uri, Task<bool>> open)
    {
        _prompt = prompt;
        _open = open;

        // The application stays visible behind the pop-up.
        On<iOS>().SetModalPresentationStyle(UIModalPresentationStyle.OverFullScreen);
        BackgroundColor = Color.FromRgba(0, 0, 0, 0.5);
        NavigationPage.SetHasNavigationBar(this, false);
        FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        AutomationId = "NotificationPage";

        var textDirection = prompt.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        var title = new Label
        {
            Text = prompt.Title,
            FontSize = 20,
            FontAttributes = FontAttributes.Bold,
            FlowDirection = textDirection,
            AutomationId = "NotificationTitle"
        };
        title.SetAppThemeColor(Label.TextColorProperty, Colors.Black, Colors.White);
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level1);

        var body = new Label
        {
            Text = prompt.Body,
            FontSize = 16,
            LineBreakMode = LineBreakMode.WordWrap,
            FlowDirection = textDirection,
            AutomationId = "NotificationBody"
        };
        body.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#222222"), Color.FromArgb("#E6E6E6"));

        _buttons = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            JustifyContent = FlexJustify.End,
            AlignItems = FlexAlignItems.Center
        };

        var layout = new Grid
        {
            RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)],
            RowSpacing = 16
        };
        layout.Add(title, row: 0);
        layout.Add(new ScrollView { Content = body }, row: 1);
        layout.Add(_buttons, row: 2);

        var card = new Border
        {
            Content = layout,
            Padding = 24,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            MaximumWidthRequest = CardWidth,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center
        };
        card.SetAppThemeColor(BackgroundColorProperty, Colors.White, Color.FromArgb("#1F1F1F"));
        card.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(Color.FromArgb("#D0D0D0")), new SolidColorBrush(Color.FromArgb("#404040")));

        Content = new Grid { Padding = 16, Children = { card } };

        ShowButtons(choosing: false);
    }

    /// <summary>Gets the answer of the user.</summary>
    public Task<NotificationResults> Answer => _answer.Task;

    /// <inheritdoc />
    protected override void OnAppearing()
    {
        base.OnAppearing();
        SemanticScreenReader.Default.Announce($"{_prompt.Title}. {_prompt.Body}");
    }

    /// <summary>The back button of Android asks when to remind, because leaving without an answer is the same as later.</summary>
    protected override bool OnBackButtonPressed()
    {
        ShowButtons(choosing: true);
        return true;
    }

    private void ShowButtons(bool choosing)
    {
        _buttons.Clear();

        if (choosing)
        {
            _buttons.Add(CreateButton(_prompt.Labels.InAnHour, "NotificationInAnHour", false, () => _answer.TrySetResult(NotificationResults.SnoozedForAnHour)));
            _buttons.Add(CreateButton(_prompt.Labels.InADay, "NotificationInADay", false, () => _answer.TrySetResult(NotificationResults.SnoozedForADay)));
        }
        else
        {
            _buttons.Add(CreateButton(_prompt.Labels.Later, "NotificationLater", false, () => ShowButtons(choosing: true)));
        }

        var hasAction = _prompt is { Action: not NotificationActions.None, ActionUrl: not null };

        _buttons.Add(CreateButton(_prompt.Labels.Confirm, "NotificationConfirm", !hasAction, () => _answer.TrySetResult(NotificationResults.Confirmed)));

        if (hasAction)
            _buttons.Add(CreateButton(_prompt.Labels.ForAction(_prompt.Action), "NotificationAction", true, OpenAction));
    }

    private async void OpenAction()
    {
        if (await _open(_prompt.ActionUrl!))
            _answer.TrySetResult(NotificationResults.ActionOpened);
    }

    private Button CreateButton(string text, string automationId, bool isPrimary, Action clicked)
    {
        var button = new Button
        {
            Text = text,
            AutomationId = automationId,
            MinimumHeightRequest = TouchHeight,
            Padding = new Thickness(20, 8),
            Margin = new Thickness(4),
            CornerRadius = 12,
            BorderWidth = 1,
            BorderColor = _accent
        };

        if (isPrimary)
        {
            button.BackgroundColor = _accent;
            button.TextColor = _onAccent;
        }
        else
        {
            button.BackgroundColor = Colors.Transparent;
            button.SetAppThemeColor(Button.TextColorProperty, Colors.Black, Colors.White);
        }

        button.Clicked += (_, _) => clicked();
        return button;
    }

    private static Color FindColor(string key, Color fallback) =>
        Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color ? color : fallback;
}
