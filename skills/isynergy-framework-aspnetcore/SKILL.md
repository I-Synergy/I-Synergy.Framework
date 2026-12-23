---
name: isynergy-framework-aspnetcore
description: "I-Synergy Framework: Use when a project hosts an ASP.NET Core app with ISynergy.Framework.AspNetCore and its add-ons - ISynergy.Framework.AspNetCore.Authentication, .Globalization, .Monitoring or .MultiTenancy. Typical requests - register the default health endpoints and JSON options, add the global exception handler, resolve the current tenant from JWT claims, configure request cultures, configure JWT or password validation options, or explain why a framework filter or endpoint behaves as it does. Key type names - AddDefaultHealthPolicies, MapDefaultHealthEndpoints, ConfigureDefaultJsonSerialization, GlobalExceptionHandler, AddMultiTenancyIntegration, UseMultiTenancyMiddleware, TenantContext, ITenantService, AddGlobalization, UseGlobalization, JwtOptions, IdentityPasswordValidator."
---

# ASP.NET Core

## Packages

- `ISynergy.Framework.AspNetCore`: default health endpoints, JSON options for minimal APIs, the global exception handler, a request-to-HTTP proxy helper, MVC filters, a model binder, and options classes. It has no single `Add...` call for the whole stack; each feature is registered separately.
- `ISynergy.Framework.AspNetCore.Authentication`: `JwtOptions` with `JwtOptionsValidator`, `IdentityPasswordOptions` with `IdentityPasswordValidator<TUser>`, and `ClaimNotFoundExceptionFilterAttribute`. It registers nothing; the application registers each type.
- `ISynergy.Framework.AspNetCore.Globalization`: request culture from the route, query string, cookie or `Accept-Language`.
- `ISynergy.Framework.AspNetCore.Monitoring`: a SignalR hub at `/monitor`. The `isynergy-framework-observability` skill covers publishing and the client.
- `ISynergy.Framework.AspNetCore.MultiTenancy`: resolves the tenant and user name from the authenticated principal into `TenantContext` and `ITenantService`.

Targets net10.0 and net11.0. `AspNetCore`, `.Authentication`, `.Globalization` and `.MultiTenancy` are Native AOT compatible. `.Monitoring` does not declare Native AOT compatibility. The reflection-based JSON overloads are not trim-safe; pass a `JsonSerializerContext`. The JWT example binds its section with `Bind`, which is reflection-based; for Native AOT, read the section by hand.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). Check the installed package's CHANGELOG entry before relying on a detail below.

Breaking changes in the `Unreleased` section of CHANGELOG.md that affect these libraries:

- `CORSOptions` is renamed `CorsOptions` (same members).
- `AddControllerWithDefaultJsonSerialization` (both overloads) is removed. For MVC use `services.AddControllers().AddJsonOptions(o => o.ApplyDefaultJsonSerializerOptions(MyContext.Default))`.
- `ConfigureDefaultJsonSerialization(services, bool)` is removed. Call the one-argument or context overload.
- `AzureOptions` and `KeyVaultOptions` are removed.
- `AddDefaultHealthPolicies()` is new. Without it, an app that calls `UseRequestTimeouts()` gets `InvalidOperationException` ("The requested timeout policy 'HealthChecks' is not available.") for `/health` and `/alive`.

## Default endpoints and JSON

Usings for the snippets below:

<!-- example: aspnetcore.usings -->
```csharp
using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.AspNetCore.Authentication.Options;
using ISynergy.Framework.AspNetCore.Authentication.Validators;
using ISynergy.Framework.AspNetCore.Extensions;
using ISynergy.Framework.AspNetCore.Globalization.Extensions;
using ISynergy.Framework.AspNetCore.Handlers;
using ISynergy.Framework.AspNetCore.MultiTenancy;
using ISynergy.Framework.AspNetCore.MultiTenancy.Extensions;
using ISynergy.Framework.Core.Abstractions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
```

<!-- example: aspnetcore.defaults -->
```csharp
builder.Services.ConfigureDefaultJsonSerialization(ExampleJsonContext.Default);
builder.Services.AddDefaultHealthPolicies();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
```

<!-- example: aspnetcore.pipeline -->
```csharp
app.UseExceptionHandler();
app.UseRequestTimeouts();
app.MapDefaultHealthEndpoints();
```

The source-generated context type used above:

<!-- example: aspnetcore.json-context -->
```csharp
[JsonSerializable(typeof(ItemResponse))]
internal sealed partial class ExampleJsonContext : JsonSerializerContext
{
}

public sealed record ItemResponse(Guid Id, string Name);
```

- `MapDefaultHealthEndpoints()` maps `/health` (all checks must pass) and `/alive` (only checks tagged `live`). Both answer 200 or 503 with `text/plain`. It uses the output cache and request timeout policy named `HealthChecks`, so call `AddDefaultHealthPolicies()` before `Build()` when the timeout middleware is used.
- `ConfigureDefaultJsonSerialization(services)` configures only minimal API JSON, and it is reflection-based. Prefer the `JsonSerializerContext` overload; every serialized type must appear on the context.
- `GlobalExceptionHandler` returns a 500 `ProblemDetails` for any unhandled exception, with the trace identifier and no exception message. A cancelled request (client gone) writes nothing and is logged at Debug.
- `MapTelemetryHealthChecks(path)` (on `IApplicationBuilder`) writes the overall status and duration, and each check's name, status and duration, as JSON. `MapTelemetryHealthChecks(path, includeDetails: true)` also writes each check's description and `Data` (every value in its string form). The route is anonymous unless you add authorization, and descriptions can carry exception messages, so ask for details only on a protected route.

## Multi-tenancy

<!-- example: aspnetcore.tenancy.registration -->
```csharp
builder.AddMultiTenancyIntegration(options =>
{
    options.TenantIdClaimType = "tenant";
    options.UsernameClaimType = "username";
    options.RequireTenant = true;
});
```

<!-- example: aspnetcore.tenancy.pipeline -->
```csharp
app.UseAuthentication();
app.UseAuthorization();
app.UseMultiTenancyMiddleware();
```

<!-- example: aspnetcore.tenancy.read -->
```csharp
Guid tenantId = tenants.TenantId;
if (tenantId == Guid.Empty)
    throw new InvalidOperationException("No tenant is resolved for this request.");

return tenantId;
```

<!-- example: aspnetcore.tenancy.impersonate -->
```csharp
using IDisposable scope = TenantContext.Use(tenantId, "background-worker");
await work(cancellationToken);
```

- The middleware reads only authenticated principals. It must run after `UseAuthentication()` and `UseAuthorization()`.
- With `RequireTenant` true (the default), an authenticated principal without a valid tenant claim throws `InvalidOperationException`, which the exception handler turns into a 500. A request that reaches the middleware before `UseAuthentication()` also throws, anonymous or not, so a wrong pipeline order fails every request instead of passing silently. Anonymous requests after `UseAuthentication()` run with an empty tenant. With `RequireTenant` false, neither check is made, and a tenant-less authenticated request runs with `Guid.Empty`. The tenant query filter then matches no tenant-scoped rows for it (fail closed), so rows stored with `TenantId == Guid.Empty` are not visible to it.
- The tenant claim must be a GUID. A value that does not parse is treated as missing, and `TenantIdFallbackClaimType` is then consulted. Configure a fallback only if it carries the tenant identifier.
- `TenantContext` is an `AsyncLocal` store. The middleware sets it for every request, to an empty value when the request resolves no tenant, and restores the previous value when the request completes. Code that runs after the middleware sees only the current request's tenant.
- `TenantContext.Use(tenantId)` sets the tenant for a background scope and restores the previous values on dispose. Its default user name is `System`.
- The claim names in the middleware are configurable, but `ISynergy.Framework.Core` helpers (`GetTenantId()`, `GetUserId()`) read the fixed claim `tenant`. Use `tenant` as the tenant claim type when you use those helpers. The monitor hub reads the claim in `MonitorSignalROptions.TenantIdClaimType` (default `tenant`); set it to the same claim as the middleware when they differ.
- `GetTenantId()` and `GetSingleClaim` reject a principal with two tenant claims. The middleware takes the first one.

## Globalization

<!-- example: aspnetcore.globalization.registration -->
```csharp
builder.AddGlobalization();
```

<!-- example: aspnetcore.globalization.pipeline -->
```csharp
app.UseGlobalization();
```

```json
{
  "GlobalizationOptions": {
    "DefaultCulture": "en-US",
    "SupportedCultures": [ "en-US", "nl-NL" ],
    "ProviderType": "Cookie"
  }
}
```

- `ProviderType` (`Route`, `QueryString`, `Cookie`, `AcceptLanguageHeader`) sets the order of the request culture providers. Route is the default.
- The route provider answers only when the first path segment is a supported culture. Otherwise it gives no result, and the providers that follow it (query string, cookie, `Accept-Language`, in the order `ProviderType` sets) decide the culture, then `DefaultCulture`. Verify the culture a request gets before relying on a fallback.
- Options are read once when the pipeline is built. Restart after a change.
- `CultureRouteConstraint` is registered in DI but is not added to the route constraint map. Add it yourself if you use culture route segments.

## Authentication options

<!-- example: aspnetcore.authentication.password -->
```csharp
services.Configure<IdentityOptions>(options => options.Password.RequiredLength = 12);
services.Configure<IdentityPasswordOptions>(options =>
    options.RequiredRegexMatch = new Regex("[^a-zA-Z0-9]", RegexOptions.None, TimeSpan.FromMilliseconds(100)));
services.AddScoped<IPasswordValidator<IdentityUser>, IdentityPasswordValidator<IdentityUser>>();
```

<!-- example: aspnetcore.authentication.jwt -->
```csharp
services.AddOptions<JwtOptions>()
    .Bind(configuration.GetSection("Jwt"))
    .ValidateOnStart();
services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
```

- `JwtOptions` has `SymmetricKeySecret` (at least 32 characters, checked for length only), `Issuer` and `Audience` (checked for non-empty). Source the secret from a secret store, never from `appsettings.json`. The library does not create or validate tokens: `IJwtTokenService` is an interface with no implementation in the package, and `JwtOptionsValidator` is not registered by any extension method.
- `IdentityPasswordValidator<TUser>` enforces the rules of `IdentityOptions.Password` (the base validator) and, in addition, the inherited `IdentityPasswordOptions` members (length, character classes, unique characters) and `RequiredRegexMatch`. The stricter rule applies. Set the rules on `IdentityPasswordOptions` only when they must be stricter than `IdentityOptions.Password`.
- `ClaimNotFoundExceptionFilterAttribute` turns a `ClaimAuthorizationException` into a challenge. Apply it to MVC controllers or actions only.

## Filters and helpers

- `ValidateModelFilterAttribute` returns 400 when `ModelState` is invalid. `NoNullModelsFilterAttribute` adds a model error for each null required argument. An optional argument that is null is allowed.
- `NullResultFilterAttribute` turns a 200 `ObjectResult` with a null value into 404.
- `NoCacheFilterAttribute` sets `Cache-Control: no-cache`.
- `RequestShouldBeLocalFilterAttribute` is for diagnostics. Do not use it as access control. It returns `ForbidResult` with no scheme, which needs an authentication scheme configured. A request that carries a forwarding header (`Forwarded`, `Via`, `X-Forwarded-*`, `X-Real-IP`) is never local, so a reverse proxy on the same host does not make a remote request pass.
- `CorsOptions`, `MaxConcurrentRequestsOptions`, `EnviromentalOptions`, `AuthenticationEndpointOptions` and `IntrospectionOptions` are plain classes. The framework does not read them. Configure CORS with `AddCors` and the other features directly.
- `HttpRequestExtensions.CreateProxyHttpRequest` and `HttpContextExtensions.SendProxiedHttpRequestAsync` do not forward hop-by-hop headers (`Connection`, `Keep-Alive`, `Proxy-Authenticate`, `Proxy-Authorization`, `Proxy-Connection`, `TE`, `Trailer`, `Transfer-Encoding`, `Upgrade`). They forward every other header except credential-like headers (`Authorization`, `Cookie`, `Proxy-Authorization`, `X-Api-Key`), which are dropped by default. Pass `forwardCredentials: true` and `credentialAllowedHosts: [...]` to forward them, and only to a host in the list (case-insensitive) that is reached over https or is a loopback address. The overload with `allowCredentialsOverHttp: true` also allows plain http. Headers named in the `Connection` header are not forwarded either. The target must be an absolute http or https URI, otherwise `ArgumentException` is thrown.
- `ToResult` and `ToPaginatedResult` take an optional `CancellationToken` in every overload. Pass the request's token when the call can be cancelled.

## Behavior that surprises

- The default health routes are anonymous and cached for 5 seconds by the output cache.
- `AddTelemetry` (on `ILoggingBuilder`) registers OpenTelemetry for the host and console exporters in Development only. Add the exporters with the `isynergy-framework-observability` skill.
- `IHttpContextAccessor` is registered by the globalization and monitor registrations with `TryAdd`. Register it yourself if you depend on its lifetime.
- `IsLocal()` treats a request with no addresses and no forwarding header as local (in-memory test servers, unix sockets). A request with a forwarding header is never local. It cannot detect a proxy that adds no forwarding header, or forwarded-headers configuration that rewrites the address to a local one and removes the headers. Use it only for diagnostics.
- `BaseViewModel.IsInitialized` is set by the derived view model through its protected setter; the base class does not set it. `CurrencySymbol` exposes the symbol passed to the constructor.

## Not exhaustive

This skill covers the entry points of the five packages. The Razor view helpers (`InlineImageAsync`, `HtmlHelperExtensions`), the MVC model binder and provider, and the monitor hub are not documented in full. Inline image helpers accept an extension with or without the leading dot. An attribute name that is not a valid HTML name throws `ArgumentException`; values are HTML-encoded.
