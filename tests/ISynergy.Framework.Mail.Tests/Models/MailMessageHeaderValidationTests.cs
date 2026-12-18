using ISynergy.Framework.Mail.Models;

namespace ISynergy.Framework.Mail.Tests.Models;

/// <summary>
/// Tests that header-bound values of <see cref="MailMessage"/> (subject, tag, content type) reject control characters.
/// </summary>
[TestClass]
public class MailMessageHeaderValidationTests
{
    [TestMethod]
    [DataRow("Hello\r\nBcc: victim@example.com")]
    [DataRow("Hello\nBcc: victim@example.com")]
    [DataRow("Hello\rBcc: victim@example.com")]
    [DataRow("Hello\0World")]
    [DataRow("Hello\tWorld")]
    public void Constructor_ControlCharacterInSubject_ThrowsArgumentException(string subject)
    {
        Assert.ThrowsExactly<ArgumentException>(() => new MailMessage(["to@example.com"], subject, "Body", false));
    }

    [TestMethod]
    public void Constructor_PlainSubject_KeepsSubject()
    {
        var message = new MailMessage(["to@example.com"], "Quarterly report", "Body", false);

        Assert.AreEqual("Quarterly report", message.Subject);
    }

    [TestMethod]
    [DataRow("tag\r\nBcc: victim@example.com")]
    [DataRow("tag\nX-Injected: 1")]
    [DataRow("tag\u0000")]
    public void Tag_ControlCharacter_ThrowsArgumentException(string tag)
    {
        var message = new MailMessage(["to@example.com"], "Subject", "Body", false);

        Assert.ThrowsExactly<ArgumentException>(() => message.Tag = tag);
        Assert.AreEqual(string.Empty, message.Tag);
    }

    [TestMethod]
    public void Tag_PlainValue_IsStored()
    {
        var message = new MailMessage(["to@example.com"], "Subject", "Body", false)
        {
            Tag = "welcome-campaign"
        };

        Assert.AreEqual("welcome-campaign", message.Tag);
    }

    [TestMethod]
    [DataRow("text/html\r\nBcc: victim@example.com")]
    [DataRow("text/plain\nX-Injected: 1")]
    public void ContentType_ControlCharacter_ThrowsArgumentException(string contentType)
    {
        var message = new MailMessage(["to@example.com"], "Subject", "Body", false);

        Assert.ThrowsExactly<ArgumentException>(() => message.ContentType = contentType);
        Assert.AreEqual(string.Empty, message.ContentType);
    }

    [TestMethod]
    public void ContentType_PlainValue_IsStored()
    {
        var message = new MailMessage(["to@example.com"], "Subject", "Body", false)
        {
            ContentType = "text/html"
        };

        Assert.AreEqual("text/html", message.ContentType);
    }
}
