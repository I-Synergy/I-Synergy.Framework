# {ApplicationName}.App.Web

Blazor web head: interactive server rendering with plain Razor components. It has no component library and no licence key. It reaches the API only through `I{ApplicationName}ApiService` from `{ApplicationName}.App.Shared`.

- `Program.cs` composes telemetry, the Razor components, the API services, the rate limit and the health checks. `/health/live` does no I/O; `/health/ready` probes the API.
- `HealthChecks/ApiHealthCheck` is a documented exception to the Kiota-only rule: it sends a GET to the API liveness route with the named client from `IHttpClientFactory` and reads only the status code.
- `HttpClientSettings` in `appsettings*.json` holds the service-discovery address the AppHost resolves. Every environment that runs the head without the AppHost sets `FallbackBaseAddress`: Development points at the local API, and Production leaves it empty on purpose, so a production host must supply a resolver or a fallback. No public host is configured anywhere.
- Outside Development the head refuses to start without host names in `AllowedHosts`, and without a default authorization policy that a registered scheme can serve or `Security:AllowAnonymous` set to `true` (`Extensions/StartupGuardExtensions.cs`).
- Rate limiting: the `web` policy allows 300 page views and new circuits per minute per client address. It stays below the limit of the API, which sees all anonymous visitors as one caller. Actions inside an open circuit are not counted.
- Behind a proxy, set `ForwardedHeaders:KnownProxies` or `ForwardedHeaders:KnownNetworks`. Otherwise all visitors share one address and one limit.
- `Extensions/SecurityHeadersExtensions.cs` holds the content security policy. It allows no inline script or style and no other host, so a component library or CDN needs a change there. `Extensions/SameOriginExtensions.cs` refuses a circuit that a page of another site opens.
- Layout: `App.razor` and `Routes.razor` at the root, `Layouts/` for the shell, `Pages/{Entities}/` for pages, `Components/` for reusable markup.
