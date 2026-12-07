#region mail.usings
using Azure.Identity;
using ISynergy.Framework.Mail.Abstractions.Services;
using ISynergy.Framework.Mail.Microsoft365.Extensions;
using ISynergy.Framework.Mail.Models;
using ISynergy.Framework.Mail.SendGrid.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
#endregion

namespace ISynergy.Framework.Skills.Mail.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-mail/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class MailExamples
{
    public static void RegisterMicrosoft365(IServiceCollection services, IConfiguration configuration)
    {
#region mail.microsoft365.registration
        services.AddMicrosoft365MailIntegration(configuration);
#endregion
    }

    public static void RegisterMicrosoft365WithCredential(IServiceCollection services, IConfiguration configuration)
    {
#region mail.microsoft365.credential
        services.AddMicrosoft365MailIntegration(configuration, credential: new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
#endregion
    }

    public static void RegisterSendGrid(IServiceCollection services, IConfiguration configuration)
    {
#region mail.sendgrid.registration
        services.AddSendGridMailIntegration(configuration);
#endregion
    }

    public static async Task SendAsync(IMailService mail, CancellationToken cancellationToken)
    {
#region mail.send
        var message = new MailMessage(["ada@example.com"], "Invoice 1001", "<p>Your invoice is ready.</p>", sendCopy: false);
        message.SetCc(["finance@example.com"]);

        bool sent = await mail.SendEmailAsync(message, cancellationToken);
#endregion
    }
}
