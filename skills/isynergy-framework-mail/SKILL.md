---
name: isynergy-framework-mail
description: "I-Synergy Framework: Use when a project sends e-mail through ISynergy.Framework.Mail with Microsoft 365 (Microsoft Graph, ISynergy.Framework.Mail.Microsoft365) or SendGrid (ISynergy.Framework.Mail.SendGrid). Typical requests - register mail sending, configure a sender mailbox or SendGrid key, send a message through IMailService, build a MailMessage with CC or BCC, AddMicrosoft365MailIntegration, AddSendGridMailIntegration, MailOptions, managed identity for mail, or mail send failures."
---

# Mail

## Packages

- `ISynergy.Framework.Mail`: abstractions and the message model (`IMailService`, `MailMessage`). It registers nothing.
- `ISynergy.Framework.Mail.Microsoft365`: sends through Microsoft Graph `sendMail`. Registers `IMailService`.
- `ISynergy.Framework.Mail.SendGrid`: sends through the SendGrid v3 API. Registers `IMailService`.

Install one provider. Both use `TryAdd`, so a second registration is ignored silently. Targets net10.0 and net11.0.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). Check the installed package's CHANGELOG entry before relying on a detail below.

Unreleased change: `Mail.Microsoft365` is identity-first. It uses a credential argument, then managed identity, and falls back to the client secret. Earlier packages used the client secret first.

## Register

Usings for the snippets below:

<!-- example: mail.usings -->
```csharp
using Azure.Identity;
using ISynergy.Framework.Mail.Abstractions.Services;
using ISynergy.Framework.Mail.Microsoft365.Extensions;
using ISynergy.Framework.Mail.Models;
using ISynergy.Framework.Mail.SendGrid.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
```

### Microsoft 365

Reads the `MailOptions` section (`{prefix}MailOptions` when a prefix is given):

```json
{
  "MailOptions": {
    "TenantId": "<tenant id>",
    "ClientId": "<app registration id>",
    "ClientSecret": "<client secret>",
    "EmailAddress": "noreply@contoso.com",
    "Sender": "Contoso Notifications",
    "UseManagedIdentity": false,
    "ManagedIdentityClientId": ""
  }
}
```

<!-- example: mail.microsoft365.registration -->
```csharp
services.AddMicrosoft365MailIntegration(configuration);
```

The sending identity is chosen in this order:

1. The `credential` argument, when passed.
2. Managed identity, when `UseManagedIdentity` is `true`. `ManagedIdentityClientId` selects a user-assigned identity; empty means `DefaultAzureCredential`.
3. Managed identity, when no `ClientSecret` is configured.
4. A client secret credential built from `TenantId`, `ClientId` and `ClientSecret`.

<!-- example: mail.microsoft365.credential -->
```csharp
services.AddMicrosoft365MailIntegration(configuration, credential: new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
```

- Whichever identity is used needs the Microsoft Graph application permission `Mail.Send` for the mailbox in `EmailAddress`.
- `EmailAddress` and `Sender` are required. The client secret path also requires `ClientId`, `TenantId` and `ClientSecret`. These checks run when `IMailService` is first resolved, not at registration.
- `Scopes` defaults to `https://graph.microsoft.com/.default`.
- Pass an explicit credential for Native AOT. `DefaultAzureCredential` is not AOT-safe, and the Graph SDK needs `IL2026` suppression at the call site.

### SendGrid

Reads the `SendGridMailOptions` section:

```json
{
  "SendGridMailOptions": {
    "Key": "<sendgrid api key>",
    "EmailAddress": "noreply@contoso.com",
    "Sender": "Contoso Notifications"
  }
}
```

<!-- example: mail.sendgrid.registration -->
```csharp
services.AddSendGridMailIntegration(configuration);
```

`Key`, `EmailAddress` and `Sender` are required; they are checked when `IMailService` is first resolved. The SendGrid SDK uses Newtonsoft.Json, so the library is not AOT-compatible.

## Operations

`IMailService.SendEmailAsync(MailMessage, CancellationToken)` returns `Task<bool>`.

- `MailMessage` takes a `List<string>` of recipients, the subject, the body and `sendCopy`. Each address is checked for CR, LF and `;` and for empty values, and an invalid address throws `ArgumentException`. The subject, `Tag` and `ContentType` reject any control character (CR, LF, NUL and the rest) with `ArgumentException`, so a value cannot start an extra header.
- `SetCc` and `SetBcc` replace the copy lists with the same checks.
- `SetFrom(address)` sets the sender of one message. It is validated like a recipient. Without it, the sender is the `EmailAddress` option, with `Sender` as the display name.
- `SendCopy` sends a copy to the sender: the resolved From address (the `SetFrom` address, or the configured mailbox).

<!-- example: mail.send -->
```csharp
var message = new MailMessage(["ada@example.com"], "Invoice 1001", "<p>Your invoice is ready.</p>", sendCopy: false);
message.SetCc(["finance@example.com"]);

await mail.SendEmailAsync(message, cancellationToken);
```

## Behavior that surprises

- A `ContentType` with the media type `text/plain` sends a plain-text body; parameters such as `charset=utf-8` are ignored. Any other value, including empty, sends HTML. Escape user input before you put it in `Message` when the body is HTML.
- `Tag` is set on `MailMessage` but no provider reads it.
- The constructor copies the recipient list, so later changes to your list are not sent.
- Microsoft 365 throws the Graph SDK's exceptions (`ODataError` and the HTTP errors) on failure and returns `true` on success. Catch them at the call site.
- SendGrid returns `true` for any 2xx response (SendGrid answers accepted mail with `202`) and `false` otherwise. It does not log the response body.
- The Microsoft 365 provider creates a Graph client for each send, and a credential once per service instance.
- Options are read once, when the provider is first resolved. Changes need a restart.

## Known defects

None are open in this build. The owner decisions that remain are listed in the release notes, not in this skill.

## Provider differences

| Topic | Microsoft 365 | SendGrid |
|---|---|---|
| Sender | `EmailAddress` mailbox, display name `Sender` | `EmailAddress` with display name `Sender` |
| Identity | Identity first (see above), client secret fallback | API key only |
| Body | Always HTML | Plain text and HTML, both the body |
| Success result | `true` | `false` on success (defect) |
| Failure | Throws Graph exceptions | Returns `false` |
| Native AOT | Possible with an explicit credential, call-site suppression | Not compatible |
