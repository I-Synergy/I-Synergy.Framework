using ISynergy.Framework.Mail.SendGrid.Options;
using ISynergy.Framework.Mail.SendGrid.Services;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Mail.SendGrid.Tests.Services;

/// <summary>
/// Tests the construction of <see cref="SendGridMailService"/>. Sending is not tested: it needs the SendGrid API.
/// </summary>
[TestClass]
public class SendGridMailServiceTests
{
    private static SendGridMailService Create(string emailAddress = "noreply@test.example", string sender = "Test Sender", string key = "SG.test-key") =>
        new(Microsoft.Extensions.Options.Options.Create(new SendGridMailOptions
        {
            EmailAddress = emailAddress,
            Sender = sender,
            Key = key
        }));

    [TestMethod]
    public void Constructor_ValidOptions_CreatesTheService()
    {
        var service = Create();

        Assert.IsNotNull(service);
    }

    [TestMethod]
    public void Constructor_EmptyEmailAddress_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Create(emailAddress: string.Empty));
    }

    [TestMethod]
    public void Constructor_EmptySender_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Create(sender: string.Empty));
    }

    [TestMethod]
    public void Constructor_EmptyKey_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Create(key: string.Empty));
    }
}
