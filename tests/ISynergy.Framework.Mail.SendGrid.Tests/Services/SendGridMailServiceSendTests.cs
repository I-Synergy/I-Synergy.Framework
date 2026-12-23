using System.Net;
using System.Text.Json;
using ISynergy.Framework.Mail.Models;
using ISynergy.Framework.Mail.SendGrid.Options;
using ISynergy.Framework.Mail.SendGrid.Services;
using OptionsX = Microsoft.Extensions.Options.Options;

namespace ISynergy.Framework.Mail.SendGrid.Tests.Services;

/// <summary>
/// Tests <see cref="SendGridMailService.SendEmailAsync"/> against a fake SendGrid endpoint. The HTTP handler
/// records the request body and returns the configured status code, so no mail is sent.
/// </summary>
[TestClass]
public class SendGridMailServiceSendTests
{
    private const string ConfiguredAddress = "noreply@test.example";
    private const string ConfiguredSender = "Test Sender";

    [TestMethod]
    public async Task SendEmailAsync_Accepted202_ReturnsTrue()
    {
        var handler = new CapturingHandler(HttpStatusCode.Accepted);
        var service = CreateService(handler);

        var result = await service.SendEmailAsync(CreateMessage(), TestContext.CancellationToken);

        Assert.IsTrue(result);
    }

    [TestMethod]
    public async Task SendEmailAsync_ServerError_ReturnsFalse()
    {
        var handler = new CapturingHandler(HttpStatusCode.InternalServerError);
        var service = CreateService(handler);

        var result = await service.SendEmailAsync(CreateMessage(), TestContext.CancellationToken);

        Assert.IsFalse(result);
    }

    [TestMethod]
    public async Task SendEmailAsync_NoFromOnMessage_SendsTheConfiguredAddressAndSender()
    {
        var handler = new CapturingHandler(HttpStatusCode.Accepted);
        var service = CreateService(handler);

        await service.SendEmailAsync(CreateMessage(), TestContext.CancellationToken);

        var from = Body(handler).GetProperty("from");
        Assert.AreEqual(ConfiguredAddress, from.GetProperty("email").GetString());
        Assert.AreEqual(ConfiguredSender, from.GetProperty("name").GetString());
    }

    [TestMethod]
    public async Task SendEmailAsync_FromSetOnMessage_UsesTheOverride()
    {
        var handler = new CapturingHandler(HttpStatusCode.Accepted);
        var service = CreateService(handler);
        var message = CreateMessage();
        message.SetFrom("other@test.example");

        await service.SendEmailAsync(message, TestContext.CancellationToken);

        Assert.AreEqual("other@test.example", Body(handler).GetProperty("from").GetProperty("email").GetString());
    }

    [TestMethod]
    public async Task SendEmailAsync_SendCopy_AddsTheResolvedFromAddressAsBcc()
    {
        var handler = new CapturingHandler(HttpStatusCode.Accepted);
        var service = CreateService(handler);
        var message = new MailMessage(["to@test.example"], "Subject", "Body", true);

        await service.SendEmailAsync(message, TestContext.CancellationToken);

        var bcc = Body(handler).GetProperty("personalizations")[0].GetProperty("bcc");
        Assert.AreEqual(ConfiguredAddress, bcc[0].GetProperty("email").GetString());
    }

    [TestMethod]
    public async Task SendEmailAsync_DefaultContentType_SendsHtmlOnly()
    {
        var handler = new CapturingHandler(HttpStatusCode.Accepted);
        var service = CreateService(handler);

        await service.SendEmailAsync(CreateMessage(), TestContext.CancellationToken);

        var content = Body(handler).GetProperty("content");
        Assert.AreEqual(1, content.GetArrayLength());
        Assert.AreEqual("text/html", content[0].GetProperty("type").GetString());
    }

    [TestMethod]
    public async Task SendEmailAsync_PlainTextContentType_SendsPlainTextOnly()
    {
        var handler = new CapturingHandler(HttpStatusCode.Accepted);
        var service = CreateService(handler);
        var message = CreateMessage();
        message.ContentType = "text/plain";

        await service.SendEmailAsync(message, TestContext.CancellationToken);

        var content = Body(handler).GetProperty("content");
        Assert.AreEqual(1, content.GetArrayLength());
        Assert.AreEqual("text/plain", content[0].GetProperty("type").GetString());
    }

    [TestMethod]
    [DataRow("text/plain; charset=utf-8")]
    [DataRow("TEXT/PLAIN ;charset=us-ascii")]
    public async Task SendEmailAsync_PlainTextWithParameters_SendsPlainTextOnly(string contentType)
    {
        var handler = new CapturingHandler(HttpStatusCode.Accepted);
        var service = CreateService(handler);
        var message = CreateMessage();
        message.ContentType = contentType;

        await service.SendEmailAsync(message, TestContext.CancellationToken);

        var content = Body(handler).GetProperty("content");
        Assert.AreEqual(1, content.GetArrayLength());
        Assert.AreEqual("text/plain", content[0].GetProperty("type").GetString());
    }

    private static MailMessage CreateMessage() => new(["to@test.example"], "Subject", "<p>Body</p>", false);

    private static SendGridMailService CreateService(HttpMessageHandler handler) =>
        new(OptionsX.Create(new SendGridMailOptions
        {
            EmailAddress = ConfiguredAddress,
            Sender = ConfiguredSender,
            Key = "SG.test-key"
        }), new HttpClient(handler));

    private static JsonElement Body(CapturingHandler handler) =>
        JsonElement.Parse(handler.Body ?? "{}");

    public TestContext TestContext { get; set; }

    private sealed class CapturingHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(statusCode);
        }
    }
}
