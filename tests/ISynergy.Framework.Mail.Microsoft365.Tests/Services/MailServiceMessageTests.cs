using Azure.Core;
using ISynergy.Framework.Mail.Microsoft365.Options;
using ISynergy.Framework.Mail.Models;
using Microsoft.Graph.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OptionsX = Microsoft.Extensions.Options.Options;

namespace ISynergy.Framework.Mail.Microsoft365.Services;

/// <summary>
/// Tests the Graph message that <see cref="Microsoft365MailService"/> builds, and the shared client and credential.
/// No request is sent to Graph.
/// </summary>
[TestClass]
public class MailServiceMessageTests
{
    [TestMethod]
    public void BuildMessage_NoFromOnMessage_UsesTheConfiguredSenderAndName()
    {
        var message = Microsoft365MailService.BuildMessage(CreateMessage(), CreateOptions());

        Assert.AreEqual("support@example.com", message.From!.EmailAddress!.Address);
        Assert.AreEqual("Support", message.From.EmailAddress.Name);
    }

    [TestMethod]
    public void BuildMessage_FromSetOnMessage_UsesTheOverride()
    {
        var mail = CreateMessage();
        mail.SetFrom("other@example.com");

        var message = Microsoft365MailService.BuildMessage(mail, CreateOptions());

        Assert.AreEqual("other@example.com", message.From!.EmailAddress!.Address);
    }

    [TestMethod]
    public void BuildMessage_SendCopy_AddsTheResolvedFromAsBcc()
    {
        var mail = new MailMessage(["to@example.com"], "Subject", "Body", true);

        var message = Microsoft365MailService.BuildMessage(mail, CreateOptions());

        Assert.IsNotNull(message.BccRecipients);
        Assert.AreEqual("support@example.com", message.BccRecipients.Single().EmailAddress!.Address);
    }

    [TestMethod]
    public void BuildMessage_DefaultContentType_IsHtml()
    {
        var message = Microsoft365MailService.BuildMessage(CreateMessage(), CreateOptions());

        Assert.AreEqual(BodyType.Html, message.Body!.ContentType);
    }

    [TestMethod]
    public void BuildMessage_PlainTextContentType_IsText()
    {
        var mail = CreateMessage();
        mail.ContentType = "text/plain";

        var message = Microsoft365MailService.BuildMessage(mail, CreateOptions());

        Assert.AreEqual(BodyType.Text, message.Body!.ContentType);
    }

    [TestMethod]
    [DataRow("text/plain; charset=utf-8", BodyType.Text)]
    [DataRow("TEXT/PLAIN ;charset=us-ascii", BodyType.Text)]
    [DataRow("text/html; charset=utf-8", BodyType.Html)]
    [DataRow("text/plainx", BodyType.Html)]
    public void BuildMessage_ContentTypeWithParameters_UsesTheMediaType(string contentType, BodyType expected)
    {
        var mail = CreateMessage();
        mail.ContentType = contentType;

        var message = Microsoft365MailService.BuildMessage(mail, CreateOptions());

        Assert.AreEqual(expected, message.Body!.ContentType);
    }

    [TestMethod]
    public void GetOrCreateGraphClient_Called_ReturnsTheSameClient()
    {
        var service = new Microsoft365MailService(OptionsX.Create(CreateOptions()), new StaticTokenCredential());

        Assert.AreSame(service.GetOrCreateGraphClient(), service.GetOrCreateGraphClient());
    }

    [TestMethod]
    public void GetOrCreateGraphClient_Endpoint_IsUsedAsTheBaseAddress()
    {
        var options = CreateOptions();
        options.Endpoint = "https://graph.example.test/v1.0";
        var service = new Microsoft365MailService(OptionsX.Create(options), new StaticTokenCredential());

        Assert.AreEqual("https://graph.example.test/v1.0", service.GetOrCreateGraphClient().RequestAdapter.BaseUrl?.TrimEnd('/'));
    }

    [TestMethod]
    public void GetOrCreateCredential_CalledConcurrently_ReturnsOneCredential()
    {
        var options = CreateOptions();
        var service = new Microsoft365MailService(OptionsX.Create(options));

        var results = new System.Collections.Concurrent.ConcurrentBag<TokenCredential>();
        Parallel.For(0, 32, _ => results.Add(service.GetOrCreateCredential()));

        var first = results.First();
        Assert.HasCount(32, results);
        Assert.IsTrue(results.All(c => ReferenceEquals(c, first)));
    }

    private static MailMessage CreateMessage() => new(["to@example.com"], "Subject", "<p>Body</p>", false);

    private static Microsoft365MailOptions CreateOptions() => new()
    {
        EmailAddress = "support@example.com",
        Sender = "Support",
        ClientId = Guid.NewGuid().ToString(),
        TenantId = Guid.NewGuid().ToString(),
        ClientSecret = "s3cret",
        Scopes = ["https://graph.microsoft.com/.default"]
    };

    private sealed class StaticTokenCredential : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new("token", DateTimeOffset.UtcNow.AddHours(1));

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
