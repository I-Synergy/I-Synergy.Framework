using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Mail.Abstractions.Services;
using ISynergy.Framework.Mail.Models;
using ISynergy.Framework.Mail.SendGrid.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace ISynergy.Framework.Mail.SendGrid.Services;

/// <summary>
/// Email service to send email through SendGrid.
/// </summary>
/// <remarks>
/// <para>
/// <strong>AOT/Trimming notice:</strong> SendGrid SDK v9.x uses <c>Newtonsoft.Json</c> for request and
/// response serialization, which is not AOT-compatible. Applications targeting
/// <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c> should use
/// <c>ISynergy.Framework.Mail.Microsoft365</c> instead.
/// </para>
/// </remarks>
internal class SendGridMailService : IMailService
{
    private readonly SendGridMailOptions _options;
    private readonly SendGridClient _sendGridClient;

    /// <summary>
    /// Constructor of Email Service.
    /// </summary>
    /// <param name="sendGridOptions">The configuration.</param>
    [ActivatorUtilitiesConstructor]
    public SendGridMailService(
        IOptions<SendGridMailOptions> sendGridOptions)
        : this(sendGridOptions, httpClient: null)
    {
    }

    /// <summary>
    /// Constructor that allows the HTTP client to be replaced, so that tests can answer requests without SendGrid.
    /// </summary>
    /// <param name="sendGridOptions">The configuration.</param>
    /// <param name="httpClient">The HTTP client to use, or <c>null</c> for the SendGrid default.</param>
    internal SendGridMailService(
        IOptions<SendGridMailOptions> sendGridOptions,
        HttpClient? httpClient)
    {
        _options = sendGridOptions.Value;
        Argument.IsNotNullOrEmpty(_options.EmailAddress);
        Argument.IsNotNullOrEmpty(_options.Sender);
        Argument.IsNotNullOrEmpty(_options.Key);

        // Create the client once to avoid exposing the API key in stack traces on every call.
        _sendGridClient = httpClient is null
            ? new SendGridClient(_options.Key)
            : new SendGridClient(httpClient, _options.Key);
    }

    /// <summary>
    /// Sends e-mail from external e-mail address(From) to other external e-mail address(To).
    /// </summary>
    /// <param name="emailMessage">The email message.</param>
    /// <param name="cancellationToken"></param>
    /// <returns><c>true</c> when SendGrid accepts the message (HTTP 2xx), <c>false</c> otherwise.</returns>
    public async Task<bool> SendEmailAsync(MailMessage emailMessage, CancellationToken cancellationToken = default)
    {
        var fromAddress = emailMessage.EmailAddressFrom ?? _options.EmailAddress;

        var personalization = new Personalization();

        if (emailMessage.EmailAddressesTo.Count > 0)
            personalization.Tos = emailMessage.EmailAddressesTo.Select(s => new EmailAddress(s)).ToList();

        if (emailMessage.EmailAddressesCc.Count > 0)
            personalization.Ccs = emailMessage.EmailAddressesCc.Select(s => new EmailAddress(s)).ToList();

        if (emailMessage.EmailAddressesBcc.Count > 0)
            personalization.Bccs = emailMessage.EmailAddressesBcc.Select(s => new EmailAddress(s)).ToList();

        if (emailMessage.SendCopy)
        {
            personalization.Bccs ??= [];
            personalization.Bccs.Add(new EmailAddress(fromAddress));
        }

        personalization.Subject = emailMessage.Subject;

        var msg = new SendGridMessage()
        {
            From = emailMessage.EmailAddressFrom is null
                ? new EmailAddress(_options.EmailAddress, _options.Sender)
                : new EmailAddress(emailMessage.EmailAddressFrom),
            Personalizations = [personalization]
        };

        // Send the body in the type the caller declared. An empty type is treated as HTML.
        if (IsPlainText(emailMessage.ContentType))
            msg.PlainTextContent = emailMessage.Message;
        else
            msg.HtmlContent = emailMessage.Message;

        var response = await _sendGridClient.SendEmailAsync(msg, cancellationToken).ConfigureAwait(false);

        // SendGrid answers an accepted message with 202 Accepted, so any 2xx status is a success.
        return (int)response.StatusCode is >= 200 and <= 299;
    }

    /// <summary>
    /// Returns true when the media type is <c>text/plain</c>, ignoring parameters such as <c>charset</c>.
    /// </summary>
    private static bool IsPlainText(string contentType) =>
        contentType.AsSpan(0, contentType.IndexOf(';') is var end && end >= 0 ? end : contentType.Length)
            .Trim()
            .Equals("text/plain", StringComparison.OrdinalIgnoreCase);
}
