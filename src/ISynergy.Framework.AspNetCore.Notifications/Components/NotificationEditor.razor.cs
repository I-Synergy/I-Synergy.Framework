using ISynergy.Framework.AspNetCore.Notifications.Enumerations;
using ISynergy.Framework.AspNetCore.Notifications.Models;
using ISynergy.Framework.AspNetCore.Notifications.Services;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace ISynergy.Framework.AspNetCore.Notifications.Components;

/// <summary>
/// Writes one notification, with a preview before it is sent.
/// </summary>
public sealed partial class NotificationEditor
{
    private static readonly (NotificationPlatforms Platform, string? Name)[] PlatformNames =
    [
        (NotificationPlatforms.Android, "Android"),
        (NotificationPlatforms.iOS, "iPhone / iPad"),
        (NotificationPlatforms.MacCatalyst, "Mac"),
        (NotificationPlatforms.Windows, "Windows"),
        (NotificationPlatforms.Web, null)
    ];

    private readonly NotificationDraft _draft = new();

    private IReadOnlyList<NotificationErrors> _errors = [];
    private string _language = NotificationMessage.FallbackLanguage;
    private NotificationUser? _user;
    private string _userSearch = string.Empty;
    private bool _userSearched;
    private DateTime? _start;
    private DateTime? _end;
    private bool _previewing;
    private bool _sending;

    /// <summary>The applications to choose from.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<NotificationApplication> Applications { get; set; } = [];

    /// <summary>The time zone of the administrator.</summary>
    [Parameter, EditorRequired]
    public TimeZoneInfo TimeZone { get; set; } = TimeZoneInfo.Utc;

    /// <summary>Sends the draft.</summary>
    [Parameter, EditorRequired]
    public EventCallback<NotificationDraft> OnSend { get; set; }

    /// <summary>Closes the editor without sending.</summary>
    [Parameter, EditorRequired]
    public EventCallback OnCancel { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        foreach (var language in Options.Languages)
            _draft.Texts[language] = new NotificationDraftText();

        // A message without an end still greets new users next year, so a month is filled in.
        _end = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZone).Date.AddDays(30).AddHours(12);
    }

    private async Task FindUserAsync()
    {
        _user = await Manager.FindUserAsync(_userSearch);
        _draft.UserId = _user?.UserId;
        _userSearched = true;
    }

    private void SetPlatform(NotificationPlatforms platform, bool selected) =>
        _draft.Platforms = selected ? _draft.Platforms | platform : _draft.Platforms & ~platform;

    private async Task PreviewAsync()
    {
        // A setting that the form does not show for this audience must not count.
        if (_draft.Audience == NotificationAudiences.Everyone)
        {
            _draft.Application = null;
            _draft.OlderThanVersion = null;
        }

        _draft.StartsAt = ToMoment(_start);
        _draft.EndsAt = ToMoment(_end);
        _errors = await Manager.ValidateAsync(_draft);
        _previewing = _errors.Count == 0;
    }

    private async Task SendAsync()
    {
        _sending = true;

        try
        {
            await OnSend.InvokeAsync(_draft);
        }
        finally
        {
            _sending = false;
        }
    }

    /// <summary>Reads what was filled in as a time in the zone of the administrator. A time that the clock skips moves an hour on.</summary>
    private DateTimeOffset? ToMoment(DateTime? local)
    {
        if (local is not { } value)
            return null;

        value = DateTime.SpecifyKind(value, DateTimeKind.Unspecified);

        if (TimeZone.IsInvalidTime(value))
            value = value.AddHours(1);

        return new DateTimeOffset(value, TimeZone.GetUtcOffset(value)).ToUniversalTime();
    }

    private string GetReceiver() => _draft.Audience switch
    {
        NotificationAudiences.User => _user?.Name ?? string.Empty,
        NotificationAudiences.Application => Applications.FirstOrDefault(application => application.Code == _draft.Application)?.Name ?? string.Empty,
        _ => ConsoleTexts.Get("Everyone")
    };

    private string GetPeriod()
    {
        var start = _start?.ToString("g", CultureInfo.CurrentCulture) ?? ConsoleTexts.Get("StartNow");
        var end = _end?.ToString("g", CultureInfo.CurrentCulture) ?? ConsoleTexts.Get("EndOpen");

        return $"{start} – {end}";
    }

    private static string GetLanguageName(string language)
    {
        try
        {
            return CultureInfo.GetCultureInfo(language).NativeName;
        }
        catch (CultureNotFoundException)
        {
            return language;
        }
    }
}
