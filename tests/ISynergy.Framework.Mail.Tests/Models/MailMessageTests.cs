using ISynergy.Framework.Mail.Models;

namespace ISynergy.Framework.Mail.Tests.Models;

/// <summary>
/// Tests the recipient and sender validation of <see cref="MailMessage"/>.
/// </summary>
[TestClass]
public class MailMessageTests
{
    [TestMethod]
    public void Constructor_CallerListChangedAfterConstruction_RecipientsAreUnchanged()
    {
        var recipients = new List<string> { "to@example.com" };
        var message = new MailMessage(recipients, "Subject", "Body", false);

        recipients.Add("evil@example.com\r\nBcc: someone@example.com");

        Assert.AreEqual(1, message.EmailAddressesTo.Count);
        Assert.AreEqual("to@example.com", message.EmailAddressesTo[0]);
    }

    [TestMethod]
    public void Constructor_InvalidRecipient_ThrowsArgumentException()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new MailMessage(["a\r\nBcc: b@example.com"], "Subject", "Body", false));
    }

    [TestMethod]
    public void SetFrom_ValidAddress_SetsTheSender()
    {
        var message = new MailMessage(["to@example.com"], "Subject", "Body", false);

        message.SetFrom("from@example.com");

        Assert.AreEqual("from@example.com", message.EmailAddressFrom);
    }

    [TestMethod]
    public void SetFrom_HeaderInjection_ThrowsArgumentException()
    {
        var message = new MailMessage(["to@example.com"], "Subject", "Body", false);

        Assert.ThrowsExactly<ArgumentException>(() => message.SetFrom("from@example.com\r\nBcc: b@example.com"));
        Assert.IsNull(message.EmailAddressFrom);
    }

    [TestMethod]
    public void SetFrom_EmptyAddress_ThrowsArgumentException()
    {
        var message = new MailMessage(["to@example.com"], "Subject", "Body", false);

        Assert.ThrowsExactly<ArgumentException>(() => message.SetFrom(string.Empty));
    }

    [TestMethod]
    public void EmailAddressFrom_NotSet_IsNull()
    {
        var message = new MailMessage(["to@example.com"], "Subject", "Body", false);

        Assert.IsNull(message.EmailAddressFrom);
    }
}
