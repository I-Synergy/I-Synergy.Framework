using Azure.Core;
using Azure.Identity;
using ISynergy.Framework.Mail.Microsoft365.Options;
using ISynergy.Framework.Mail.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OptionsX = Microsoft.Extensions.Options.Options;

namespace ISynergy.Framework.Mail.Microsoft365.Services;

/// <summary>
/// Tests for the message that <see cref="Microsoft365MailService.SendEmailAsync"/> builds before it calls Graph.
/// The credential rejects every token request, so the send stops before any network call. The recipient
/// mapping itself is not observable from outside the service; these tests prove the send reaches authentication
/// once the message has been built, for each combination of recipients.
/// </summary>
[TestClass]
public class MailServiceSendTests
{
    [TestMethod]
    public async Task SendEmailAsync_WithToCcBccAndCopy_RequestsTokenOnce()
    {
        var credential = new RejectingTokenCredential();
        var service = new Microsoft365MailService(OptionsX.Create(CreateOptions()), credential);
        var message = new MailMessage(["to@example.com"], "Subject", "Body", true);
        message.SetCc(["cc@example.com"]);
        message.SetBcc(["bcc@example.com"]);

        await Assert.ThrowsExactlyAsync<AuthenticationFailedException>(() => service.SendEmailAsync(message, TestContext.CancellationToken));

        Assert.AreEqual(1, credential.RequestCount);
    }

    [TestMethod]
    public async Task SendEmailAsync_WithToOnly_RequestsTokenOnce()
    {
        var credential = new RejectingTokenCredential();
        var service = new Microsoft365MailService(OptionsX.Create(CreateOptions()), credential);
        var message = new MailMessage(["to@example.com"], "Subject", "Body", false);

        await Assert.ThrowsExactlyAsync<AuthenticationFailedException>(() => service.SendEmailAsync(message, TestContext.CancellationToken));

        Assert.AreEqual(1, credential.RequestCount);
    }

    private static Microsoft365MailOptions CreateOptions() => new()
    {
        EmailAddress = "support@example.com",
        Sender = "Support",
        ClientId = Guid.NewGuid().ToString(),
        TenantId = Guid.NewGuid().ToString(),
        ClientSecret = "s3cret",
        Scopes = ["https://graph.microsoft.com/.default"]
    };

    public TestContext TestContext { get; set; }

    private sealed class RejectingTokenCredential : TokenCredential
    {
        public int RequestCount { get; private set; }

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            RequestCount++;
            throw new AuthenticationFailedException("Token request rejected by test credential.");
        }

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            RequestCount++;
            throw new AuthenticationFailedException("Token request rejected by test credential.");
        }
    }
}
