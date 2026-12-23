# API Security Patterns

## Middleware Order (Program.cs)

```csharp
var app = builder.Build();

app.EnsureSecureStartup();                 // refuses to start outside Development without host names and a default policy

app.UseTrustedForwardedHeaders();
app.UseSecurityHeaders();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
    app.MapOpenApi();                      // the document is served in Development only
app.UseHttpsRedirection();                 // 1. HTTPS first
app.UseCors();                             // 2. only when a browser calls the API directly
app.UseAuthentication();                   // 3. identifies the caller
app.UseRateLimiter();                      // 4. partitions by that identity
app.UseAuthorization();                    // 5. decides

app.Map{Entity}Endpoints();

app.Run();
```

The order is fixed. Authentication runs before the rate limiter so the limit is per caller, not per shared proxy address. A startup filter answers the health probes before this pipeline, so a default authorization policy cannot fail them. The order of the web head is in critical rule 23.

## Input Validation

Every POST/PUT route must use Data Annotations on the request model and the `.WithValidation<T>()` filter.

**Model:**
```csharp
using System.ComponentModel.DataAnnotations;

public sealed record CreateEntity
{
    [Required, MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required, Range(1, 10000)]
    public int Value { get; init; }

    [MaxLength(500)]
    public string? Description { get; init; }
}
```

**Validation filter:**
```csharp
// File: {ApplicationName}.Service.Api/Extensions/ValidationExtensions.cs

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Microsoft.AspNetCore.Builder;

public static class ValidationExtensions
{
    public static RouteHandlerBuilder WithValidation<T>(this RouteHandlerBuilder builder)
    {
        builder.AddEndpointFilter(async (context, next) =>
        {
            var argument = context.Arguments.OfType<T>().FirstOrDefault();
            if (argument is null)
                return TypedResults.BadRequest("Invalid request body");

            var results = new List<ValidationResult>();
            if (!Validator.TryValidateObject(argument, new ValidationContext(argument), results, true))
            {
                // Group by member, so two errors on one member are reported together instead of throwing on a duplicate key.
                var errors = results
                    .SelectMany(result => result.MemberNames.DefaultIfEmpty(string.Empty)
                        .Select(member => (Member: member, Message: result.ErrorMessage ?? "The value is not valid.")))
                    .GroupBy(entry => entry.Member, StringComparer.Ordinal)
                    .ToDictionary(
                        group => group.Key,
                        group => group.Select(entry => entry.Message).ToArray(),
                        StringComparer.Ordinal);

                return TypedResults.ValidationProblem(errors);
            }

            return await next(context);
        });

        return builder;
    }
}
```

**Route usage:**
```csharp
group.MapPost("", AddEntityAsync)
    .Accepts<CreateEntity>("application/json")
    .WithValidation<CreateEntity>()
    .ProducesValidationProblem();
```

## Rate Limiting

One named policy, `RateLimits.Api` (`"api"`), is registered by `AddApiRateLimiting()` and attached to every route group. It is partitioned per caller, so one caller cannot use up another's limit:

- The partition is the authenticated subject when the request has one, otherwise the remote IP address (IPv6 grouped by /64).
- Each partition is a fixed window of 1000 requests per minute, with no queue.
- A rejected request gets `429 Too Many Requests` and a `Retry-After` header. Every route declares `.Produces(StatusCodes.Status429TooManyRequests)`.
- Forwarded headers are read only from the proxies in `ForwardedHeaders:KnownProxies` and `ForwardedHeaders:KnownNetworks`. A deployment behind a proxy lists that proxy before it relies on the address partition.
- The limiter is per process. Replicas each allow the full limit.

```csharp
// Program.cs
builder.Services.AddApiRateLimiting();     // registers the "api" policy, partitioned per caller
app.UseRateLimiter();                      // after UseAuthentication, before UseAuthorization

// Every endpoint group carries the policy
var group = app.MapGroup("/{entities}")
    .RequireRateLimiting(RateLimits.Api);
```

Do not add a second limiter with its own inline options, and do not attach the policy to one route only. A stricter limit for a sensitive route is a second named policy, added with `AddPolicy` and attached with `RequireRateLimiting` to that route.

## CORS

```csharp
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("https://app.yourdomain.com")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();
app.UseCors();
```

Rules:
- Never combine `.AllowAnyOrigin()` with `.AllowCredentials()` — they're mutually exclusive
- Always specify explicit origins; never use `AllowAnyOrigin()` in production

## HTTPS

```csharp
app.UseHttpsRedirection();
```

Mandatory for all environments. Aspire handles TLS at the infrastructure level, but `UseHttpsRedirection` remains for all other scenarios (direct Kestrel, non-Aspire deployments). HSTS is sent only outside Development.

## Exposure and Start-Up

- The AppHost declares no external endpoints. The API and the web head bind to localhost; a deployment publishes them through its own ingress.
- `app.EnsureSecureStartup()` runs once after `builder.Build()`. Outside Development the host refuses to start unless `AllowedHosts` lists the real host names, and `AuthorizationOptions.FallbackPolicy` is configured with a usable scheme or `Security:AllowAnonymous` is `true`. The scaffold sets neither, so a deployment must choose one.
- The OpenAPI document is mapped in Development only.

## Authorization

The scaffold registers no authentication scheme, and its sample routes hold no owned data and declare no authorization of their own. A route group over owned data calls `RequireAuthorization()`. A deployment adds a scheme and sets the default policy:

```csharp
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
```

A fallback policy needs a scheme that can challenge. Without one, a rejected request is answered 500, not 401.

**Per-endpoint role-based:**
```csharp
group.MapGet("accounts", GetAccountsAsync)
    .RequireAuthorization(options =>
    {
        options.RequireAuthenticatedUser();
        options.RequireRole(nameof(Roles.Admin));
    });
```

**Anti-forgery (for cookie-based auth):**
```csharp
// Program.cs: the client sends the token in this header
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");

group.MapPost("verify/accept", VerifyAcceptAsync)
    .RequireAuthorization(options => options.RequireAuthenticatedUser())
    .ValidateAntiforgery();
```

`ValidateAntiforgery` is the endpoint filter in `.ai/patterns/api-patterns.md` (Anti-Forgery Protection). Minimal APIs have no built-in `ValidateAntiforgeryToken()`, and `UseAntiforgery()` alone rejects only form posts.

## Quick Checklist

- [ ] Validation filter on all POST/PUT routes
- [ ] `RateLimits.Api` policy registered and attached to every route group; 429 with Retry-After declared
- [ ] CORS with explicit origins (not AllowAnyOrigin), only when a browser calls the API directly
- [ ] HTTPS redirection enabled
- [ ] `EnsureSecureStartup()` called; a fallback policy or `Security:AllowAnonymous` is a deliberate deployment choice
- [ ] Middleware order: HTTPS → probes → Authentication → RateLimiter → Authorization
- [ ] Anti-forgery on state-changing cookie-authenticated routes
