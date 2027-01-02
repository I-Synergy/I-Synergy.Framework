using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;

/// <summary>Accepts the identifier of a user as the access token, in the header or, for a WebSocket, in the address.</summary>
public sealed class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = Request.Headers.Authorization.ToString() is { Length: > 7 } header ? header[7..] : Request.Query["access_token"].ToString();

        if (token.Length == 0)
            return Task.FromResult(AuthenticateResult.NoResult());

        if (token == "expired")
            return Task.FromResult(AuthenticateResult.Fail("The token expired."));

        var identity = new ClaimsIdentity([new Claim("sub", token), new Claim("name", "Test")], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
