# OWASP API Security Top 10 — .NET Patterns

One worked example per OWASP API Top 10 category, in this template's CQRS/OpenIddict idiom. Load this when hardening an endpoint, reviewing API authorization, or auditing coverage of the Top 10 list. The summary checklist lives in `SKILL.md`.

## OWASP API Security Top 10

### 1. Broken Object Level Authorization
```csharp
// ❌ WRONG - No authorization check
app.MapGet("/{entities}/{id}", async (Guid id, IQueryHandler handler) =>
{
    var query = new Get{Entity}ByIdQuery(id);
    return await handler.HandleAsync(query);
});

// ✅ CORRECT - Verify user owns the resource
app.MapGet("/{entities}/{id}", async (
    Guid id,
    IQueryHandler handler,
    ClaimsPrincipal user) =>
{
    var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    var query = new Get{Entity}ByIdQuery(id);
    var {entity} = await handler.HandleAsync(query);

    if ({entity}.UserId.ToString() != userId)
        return Results.Forbid();

    return Results.Ok({entity});
}).RequireAuthorization();
```

### 2. Broken Authentication
```csharp
// ✅ CORRECT - Configure OpenIddict
builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        options.UseEntityFrameworkCore()
            .UseDbContext<DataContext>();
    })
    .AddServer(options =>
    {
        options.SetAuthorizationEndpointUris("/connect/authorize")
            .SetTokenEndpointUris("/connect/token");

        // No password grant: clients use the authorization code flow with PKCE
        options.AllowAuthorizationCodeFlow()
            .AllowRefreshTokenFlow()
            .RequireProofKeyForCodeExchange();

        // Two certificates from Key Vault. Tokens are signed with an asymmetric key: OpenIddict requires one, and
        // a service that validates tokens then holds only the public key.
        options.AddEncryptionCertificate(X509CertificateLoader.LoadPkcs12(
            Convert.FromBase64String(configuration["OpenIddict:EncryptionCertificate"]!), password: null));

        options.AddSigningCertificate(X509CertificateLoader.LoadPkcs12(
            Convert.FromBase64String(configuration["OpenIddict:SigningCertificate"]!), password: null));

        options.UseAspNetCore()
            .EnableAuthorizationEndpointPassthrough()
            .EnableTokenEndpointPassthrough();
    })
    .AddValidation(options =>
    {
        options.UseLocalServer();
        options.UseAspNetCore();
    });
```

### 3. Broken Object Property Level Authorization
```csharp
// ❌ WRONG - Exposing internal properties
public record UserResponse(
    Guid UserId,
    string Email,
    string PasswordHash,  // ❌ NEVER expose
    string Role
);

// ✅ CORRECT - Only expose safe properties
public record UserResponse(
    Guid UserId,
    string Email,
    string Role
);
```

### 4. Unrestricted Resource Consumption
```csharp
// ✅ CORRECT - one named policy, partitioned per caller, attached to every route group
// Program.cs
builder.Services.AddApiRateLimiting();   // registers "api": 1000 requests per minute per subject, else per IP (IPv6 at /64)
app.UseAuthentication();
app.UseRateLimiter();                    // after authentication, so the partition is the caller
app.UseAuthorization();

var group = app.MapGroup("/api")
    .RequireRateLimiting(RateLimits.Api);  // 429 with Retry-After when a caller exceeds the window
```

### 5. Broken Function Level Authorization
```csharp
// ❌ WRONG - No role check for admin operation
app.MapDelete("/users/{id}", async (Guid id, ICommandHandler handler) =>
{
    var command = new DeleteUserCommand(id);
    return await handler.HandleAsync(command);
}).RequireAuthorization(); // Not enough!

// ✅ CORRECT - Require admin role
app.MapDelete("/users/{id}", async (Guid id, ICommandHandler handler) =>
{
    var command = new DeleteUserCommand(id);
    return await handler.HandleAsync(command);
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
```

### 6. Unrestricted Access to Sensitive Business Flows
```csharp
// ✅ CORRECT - Implement business logic checks
public sealed class TransferFundsCommandHandler(
    DataContext dataContext,
    ILogger<TransferFundsCommandHandler> logger
) : ICommandHandler<TransferFundsCommand, TransferFundsResponse>
{
    public async Task<TransferFundsResponse> HandleAsync(
        TransferFundsCommand command,
        CancellationToken cancellationToken = default)
    {
        // A negative amount would move money the other way
        if (command.Amount <= 0m)
            throw new BusinessRuleException("The amount must be greater than zero");

        if (command.Amount > 10000m)
            throw new BusinessRuleException("Transfers over $10,000 require approval");

        // Only the caller's own account. The endpoint sets command.UserId from the token, never from the body.
        var sourceAccount = await dataContext.Accounts.FirstOrDefaultAsync(
            account => account.AccountId == command.SourceAccountId && account.OwnerId == command.UserId,
            cancellationToken);

        if (sourceAccount is null)
            throw new AccountNotFoundException(command.SourceAccountId);

        var targetAccount = await dataContext.Accounts.FirstOrDefaultAsync(
            account => account.AccountId == command.TargetAccountId, cancellationToken);

        if (targetAccount is null || targetAccount.AccountId == sourceAccount.AccountId)
            throw new AccountNotFoundException(command.TargetAccountId);

        if (sourceAccount.Balance < command.Amount)
            throw new InsufficientFundsException("Insufficient funds for transfer");

        sourceAccount.Balance -= command.Amount;
        targetAccount.Balance += command.Amount;

        try
        {
            // Account.RowVersion is a concurrency token ([Timestamp]). Without it, two parallel transfers
            // both pass the balance check and the same money is spent twice.
            await dataContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException("The account changed during the transfer. Try again.");
        }

        logger.LogInformation("Transferred from {SourceAccountId}", sourceAccount.AccountId);
        return new TransferFundsResponse(sourceAccount.AccountId);
    }
}
```

The refusals above (`AccountNotFoundException`, `InsufficientFundsException`, `BusinessRuleException`) reach the caller only when they derive from `DomainRefusalException` or `ResourceNotFoundException`. Any other exception is answered as a generic 500 without its text (critical rule 32).

### 7. Server Side Request Forgery (SSRF)
```csharp
// ❌ WRONG - User-provided URL without validation
app.MapPost("/fetch", async (string url) =>
{
    var client = new HttpClient();
    return await client.GetStringAsync(url); // ❌ Dangerous!
});

// ✅ CORRECT - Allowlist hosts, HTTPS only, no redirects, and connect only to an address that was checked
app.MapPost("/fetch", async (string url, CancellationToken cancellationToken) =>
{
    var allowedDomains = new[] { "api.example.com", "trusted-service.com" };

    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort)
        return Results.BadRequest("Only absolute HTTPS URLs on port 443 are allowed");

    if (!allowedDomains.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
        return Results.BadRequest("Domain not allowed");

    try
    {
        return Results.Text(await OutboundFetch.Client.GetStringAsync(uri, cancellationToken));
    }
    catch (HttpRequestException)
    {
        return Results.Problem("The URL could not be fetched", statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireAuthorization();

public static class OutboundFetch
{
    public static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, // a redirect can point at an internal address
        UseProxy = false,          // a proxy resolves the name itself, outside the check below
        ConnectCallback = ConnectToPublicAddressAsync
    })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 1024 * 1024
    };

    private static readonly IPNetwork[] BlockedNetworks =
    [
        IPNetwork.Parse("0.0.0.0/8"), IPNetwork.Parse("10.0.0.0/8"), IPNetwork.Parse("100.64.0.0/10"),
        IPNetwork.Parse("127.0.0.0/8"), IPNetwork.Parse("169.254.0.0/16"), IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.0.0.0/24"), IPNetwork.Parse("192.168.0.0/16"), IPNetwork.Parse("198.18.0.0/15"),
        IPNetwork.Parse("224.0.0.0/4"), IPNetwork.Parse("240.0.0.0/4"), // multicast, reserved and broadcast
        IPNetwork.Parse("::/96"), IPNetwork.Parse("fc00::/7"),          // ::, ::1 and IPv4-compatible; unique local
        IPNetwork.Parse("fe80::/9"), IPNetwork.Parse("ff00::/8"),       // link-local and site-local; multicast
        IPNetwork.Parse("64:ff9b::/96"), IPNetwork.Parse("64:ff9b:1::/48"), // NAT64 embeds an IPv4 address
        IPNetwork.Parse("2001::/32"), IPNetwork.Parse("2002::/16")      // Teredo and 6to4 embed one too
    ];

    public static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        return !BlockedNetworks.Any(network => network.Contains(address));
    }

    // Resolve once, check, then connect to the checked addresses. A check before the request is not enough:
    // the client resolves the name again, and the second answer can be a private address (DNS rebinding).
    private static async ValueTask<Stream> ConnectToPublicAddressAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);
        if (addresses.Length == 0 || !addresses.All(IsPublicAddress))
            throw new HttpRequestException("The host does not resolve to a public address");

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
```

### 8. Security Misconfiguration
```csharp
// ✅ CORRECT - Security headers
app.Use(async (context, next) =>
{
    // Assign, do not Add: Add throws when the header is already set. No X-XSS-Protection: browsers dropped the
    // filter, and it caused leaks of its own. The Content-Security-Policy replaces it.
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'";
    context.Response.Headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";

    await next();
});

// ✅ CORRECT - CORS configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowedOrigins", builder =>
    {
        builder
            .WithOrigins("https://yourdomain.com", "https://app.yourdomain.com")
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials();
    });
});

app.UseCors("AllowedOrigins");
```

### 9. Improper Inventory Management
```csharp
// ✅ CORRECT - API versioning
var versionSet = app.NewApiVersionSet()
    .HasApiVersion(new ApiVersion(1, 0))
    .HasApiVersion(new ApiVersion(2, 0))
    .ReportApiVersions()
    .Build();

app.MapGet("/{entities}/{id}", /* handler */)
    .WithApiVersionSet(versionSet)
    .MapToApiVersion(1.0);

app.MapGet("/{entities}/{id}", /* handler v2 */)
    .WithApiVersionSet(versionSet)
    .MapToApiVersion(2.0);
```

### 10. Unsafe Consumption of APIs
```csharp
// ✅ CORRECT - Resilience for external APIs
builder.Services.AddHttpClient("external-api", client =>
{
    client.BaseAddress = new Uri("https://api.external.com");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
})
.AddStandardResilienceHandler(options =>
{
    options.Retry.MaxRetryAttempts = 3;
    options.CircuitBreaker.FailureRatio = 0.5;
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(30);
});

// Validate responses
public async Task<ExternalData> FetchExternalDataAsync(string id)
{
    // Escape the value: an id such as "../admin" must not change the path
    var response = await _httpClient.GetAsync($"/data/{Uri.EscapeDataString(id)}");

    if (!response.IsSuccessStatusCode)
    {
        _logger.LogWarning(
            "External API returned {StatusCode} for ID {Id}",
            response.StatusCode, id);
        throw new ExternalApiException("Failed to fetch external data");
    }

    var data = await response.Content.ReadFromJsonAsync<ExternalData>();

    // Validate response
    if (data is null || string.IsNullOrEmpty(data.Id))
        throw new InvalidDataException("Invalid response from external API");

    return data;
}
```
