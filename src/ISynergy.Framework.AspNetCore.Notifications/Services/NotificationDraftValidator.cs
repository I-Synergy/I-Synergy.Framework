using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Configurations;
using ISynergy.Framework.AspNetCore.Notifications.Enumerations;
using ISynergy.Framework.AspNetCore.Notifications.Models;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <summary>
/// Checks a draft before it is sent.
/// </summary>
internal sealed class NotificationDraftValidator(INotificationAudienceProvider audiences, NotificationServerOptions options, TimeProvider clock)
{
    /// <summary>Gets what has to be corrected.</summary>
    public async Task<IReadOnlyList<NotificationErrors>> ValidateAsync(NotificationDraft draft, CancellationToken cancellationToken)
    {
        List<NotificationErrors> errors =
        [
            .. ValidateTexts(draft),
            .. await ValidateAudienceAsync(draft, cancellationToken).ConfigureAwait(false)
        ];

        if ((draft.Platforms & NotificationPlatforms.All) == 0)
            errors.Add(NotificationErrors.PlatformRequired);

        if (!string.IsNullOrWhiteSpace(draft.OlderThanVersion))
        {
            if (!NotificationVersion.TryParse(draft.OlderThanVersion, out _))
                errors.Add(NotificationErrors.VersionInvalid);

            if (string.IsNullOrWhiteSpace(draft.Application))
                errors.Add(NotificationErrors.VersionNeedsApplication);
        }

        if (draft.EndsAt is { } end && (end <= clock.GetUtcNow() || end <= draft.StartsAt))
            errors.Add(NotificationErrors.PeriodInvalid);

        if (draft.Action == NotificationActions.Link && !IsAllowedLink(draft.ActionUrl))
            errors.Add(NotificationErrors.LinkNotAllowed);

        return errors;
    }

    private IEnumerable<NotificationErrors> ValidateTexts(NotificationDraft draft)
    {
        var texts = draft.Texts.Where(text => !text.Value.IsEmpty).ToList();

        if (!texts.Exists(text => string.Equals(text.Key, NotificationMessage.FallbackLanguage, StringComparison.OrdinalIgnoreCase)))
            yield return NotificationErrors.EnglishRequired;

        if (texts.Exists(text => string.IsNullOrWhiteSpace(text.Value.Title) || string.IsNullOrWhiteSpace(text.Value.Body)))
            yield return NotificationErrors.TextIncomplete;

        if (texts.Exists(text => text.Value.Title.Trim().Length > NotificationTranslationConfiguration.TitleLength
            || text.Value.Body.Trim().Length > NotificationTranslationConfiguration.BodyLength))
            yield return NotificationErrors.TextTooLong;

        if (texts.Exists(text => !options.Languages.Contains(text.Key, StringComparer.OrdinalIgnoreCase)))
            yield return NotificationErrors.LanguageUnknown;
    }

    private async Task<List<NotificationErrors>> ValidateAudienceAsync(NotificationDraft draft, CancellationToken cancellationToken)
    {
        List<NotificationErrors> errors = [];

        var needsApplication = draft.Audience == NotificationAudiences.Application
            || (draft.Audience == NotificationAudiences.User && !string.IsNullOrWhiteSpace(draft.Application));

        if (needsApplication)
        {
            var applications = await audiences.GetApplicationsAsync(cancellationToken).ConfigureAwait(false);

            if (!applications.Any(application => application.Code == draft.Application))
                errors.Add(NotificationErrors.ApplicationUnknown);
        }

        if (draft.Audience == NotificationAudiences.User
            && (draft.UserId is not { } userId || (await audiences.GetUsersAsync([userId], cancellationToken).ConfigureAwait(false)).Count == 0))
            errors.Add(NotificationErrors.UserUnknown);

        return errors;
    }

    private bool IsAllowedLink(string? address) =>
        address is { Length: <= NotificationConfiguration.UrlLength }
        && Uri.TryCreate(address, UriKind.Absolute, out var url)
        && url.Scheme == Uri.UriSchemeHttps
        && url.UserInfo.Length == 0
        && options.AllowedLinkHosts.Any(host => string.Equals(url.IdnHost, host, StringComparison.OrdinalIgnoreCase)
            || url.IdnHost.EndsWith($".{host}", StringComparison.OrdinalIgnoreCase));
}
