using Azure.Core;
using Azure.Identity;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Mail.Abstractions.Services;
using ISynergy.Framework.Mail.Microsoft365.Options;
using ISynergy.Framework.Mail.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Users.Item.SendMail;

namespace ISynergy.Framework.Mail.Microsoft365.Services;

/// <summary>
/// Class MailService.
/// Implements the <see cref="IMailService" />
/// </summary>
/// <seealso cref="IMailService" />
/// <remarks>
/// <para>
/// <strong>AOT/Trimming notice:</strong> <see cref="GraphServiceClient"/> in the Microsoft.Graph SDK uses
/// reflection-based JSON serialization for Graph API responses and may not be fully AOT-compatible depending
/// on the version in use. Applications targeting <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c> should
/// suppress <c>IL2026</c> warnings at the <c>AddMicrosoft365MailIntegration</c> call site or verify that the
/// installed Microsoft.Graph version ships with full AOT annotations.
/// </para>
/// </remarks>
internal class Microsoft365MailService : IMailService
{
    /// <summary>
    /// The mail options
    /// </summary>
    private readonly Microsoft365MailOptions _mailOptions;

    private readonly TokenCredential? _credential;
    private readonly Lock _credentialLock = new();
    private readonly Lock _graphClientLock = new();
    private TokenCredential? _resolvedCredential;
    private GraphServiceClient? _graphClient;

    /// <summary>
    /// Constructor of Email Service.
    /// </summary>
    /// <param name="mailOptions">The configuration.</param>
    /// <param name="credential">
    /// Optional credential for identity-based authentication. When omitted, identity is used when
    /// <see cref="Microsoft365MailOptions.UseManagedIdentity"/> is set or no client secret is
    /// configured; otherwise the client secret is used.
    /// </param>
    public Microsoft365MailService(
        IOptions<Microsoft365MailOptions> mailOptions,
        TokenCredential? credential = null)
    {
        _mailOptions = mailOptions.Value;
        _credential = credential;

        Argument.IsNotNullOrEmpty(_mailOptions.EmailAddress);
        Argument.IsNotNullOrEmpty(_mailOptions.Sender);

        if (!UseIdentity)
        {
            Argument.IsNotNullOrEmpty(_mailOptions.ClientId);
            Argument.IsNotNullOrEmpty(_mailOptions.TenantId);
            Argument.IsNotNullOrEmpty(_mailOptions.ClientSecret);
        }
    }

    /// <summary>
    /// Gets a value indicating whether identity-based authentication should be used.
    /// </summary>
    private bool UseIdentity
        => _credential is not null
           || _mailOptions.UseManagedIdentity
           || string.IsNullOrWhiteSpace(_mailOptions.ClientSecret);

    /// <summary>
    /// Send email as an asynchronous operation.
    /// </summary>
    /// <param name="emailMessage">The email message.</param>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>A Task&lt;System.Boolean&gt; representing the asynchronous operation.</returns>
    public async Task<bool> SendEmailAsync(MailMessage emailMessage, CancellationToken cancellationToken = default)
    {
        var message = BuildMessage(emailMessage, _mailOptions);

        var client = GetOrCreateGraphClient();
        var body = new SendMailPostRequestBody
        {
            Message = message,
            SaveToSentItems = true
        };

        await client.Users[_mailOptions.EmailAddress]
            .SendMail
            .PostAsync(body, cancellationToken: cancellationToken);

        return true;
    }

    /// <summary>
    /// Builds the Graph message for a mail message. Recipients, sender, copy and body type are mapped here.
    /// </summary>
    /// <param name="emailMessage">The mail message.</param>
    /// <param name="options">The Microsoft 365 options that supply the default sender.</param>
    /// <returns>The Graph message.</returns>
    internal static Message BuildMessage(MailMessage emailMessage, Microsoft365MailOptions options)
    {
        var message = new Message();

        static Recipient CreateRecipient(string address) => new Recipient { EmailAddress = new EmailAddress { Address = address } };

        if (emailMessage.EmailAddressFrom is not null)
            message.From = CreateRecipient(emailMessage.EmailAddressFrom);
        else
            message.From = new Recipient { EmailAddress = new EmailAddress { Address = options.EmailAddress, Name = options.Sender } };

        if (emailMessage.EmailAddressesTo.Count > 0)
            message.ToRecipients = emailMessage.EmailAddressesTo.EnsureNotNull().Select(CreateRecipient).ToList();

        if (emailMessage.EmailAddressesCc.Count > 0)
            message.CcRecipients = emailMessage.EmailAddressesCc.EnsureNotNull().Select(CreateRecipient).ToList();

        if (emailMessage.EmailAddressesBcc.Count > 0 || emailMessage.SendCopy)
        {
            var recipients = emailMessage.EmailAddressesBcc.EnsureNotNull().Select(CreateRecipient).ToList();

            if (emailMessage.SendCopy)
                recipients.Add(message.From);

            message.BccRecipients = recipients;
        }

        message.Subject = emailMessage.Subject;

        // Send the body in the type the caller declared. An empty type is treated as HTML.
        message.Body = new ItemBody
        {
            ContentType = IsPlainText(emailMessage.ContentType)
                ? BodyType.Text
                : BodyType.Html,
            Content = emailMessage.Message
        };

        return message;
    }

    /// <summary>
    /// Returns true when the media type is <c>text/plain</c>, ignoring parameters such as <c>charset</c>.
    /// </summary>
    private static bool IsPlainText(string contentType) =>
        contentType.AsSpan(0, contentType.IndexOf(';') is var end && end >= 0 ? end : contentType.Length)
            .Trim()
            .Equals("text/plain", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the Graph client, creating it once. The client is bound to the configured <c>Endpoint</c> option.
    /// </summary>
    /// <returns>The Graph service client.</returns>
    internal GraphServiceClient GetOrCreateGraphClient()
    {
        lock (_graphClientLock)
        {
            _graphClient ??= new GraphServiceClient(GetOrCreateCredential(), _mailOptions.Scopes, _mailOptions.Endpoint);
            return _graphClient;
        }
    }

    /// <summary>
    /// Resolves the credential used to authenticate with Microsoft Graph.
    /// Identity-based authentication takes precedence; the client secret is the fallback.
    /// </summary>
    /// <remarks>
    /// <see cref="DefaultAzureCredential"/> probes several credential sources and is not fully
    /// trim/AOT safe. Applications publishing with <c>PublishAot</c> should pass an explicit
    /// <see cref="TokenCredential"/> or set
    /// <see cref="Microsoft365MailOptions.ManagedIdentityClientId"/> to use
    /// <see cref="ManagedIdentityCredential"/>.
    /// </remarks>
    internal TokenCredential GetOrCreateCredential()
    {
        if (_credential is not null)
            return _credential;

        lock (_credentialLock)
        {
            _resolvedCredential ??= ResolveCredential();
            return _resolvedCredential;
        }
    }

    private TokenCredential ResolveCredential()
    {
        if (UseIdentity)
        {
            return string.IsNullOrWhiteSpace(_mailOptions.ManagedIdentityClientId)
                ? new DefaultAzureCredential()
                : new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(_mailOptions.ManagedIdentityClientId));
        }

        return new ClientSecretCredential(
            _mailOptions.TenantId,
            _mailOptions.ClientId,
            _mailOptions.ClientSecret,
            new TokenCredentialOptions
            {
                AuthorityHost = AzureAuthorityHosts.AzurePublicCloud
            });
    }
}
