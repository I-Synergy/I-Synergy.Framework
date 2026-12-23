# {ApplicationName}.Service.Api

HTTP host for the application. It composes the telemetry, data context, CQRS handlers, rate limiting, API versioning, OpenAPI document and health probes, then maps the endpoint groups from `{ApplicationName}.Services`.

- The host refuses to start outside Development unless `AllowedHosts` lists host names, and `AuthorizationOptions.FallbackPolicy` is configured with a registered scheme or `Security:AllowAnonymous` is `true` (`Extensions/StartupGuardExtensions.cs`). The scaffold sets none of them, so a deployment chooses explicitly.
- Rate limiting: the `api` policy allows 1000 requests per minute per caller, partitioned by the authenticated subject or otherwise by client IP (IPv6 at /64). A rejected request gets 429 with `Retry-After`. Forwarded headers are read only from the proxies in `ForwardedHeaders:KnownProxies` and `ForwardedHeaders:KnownNetworks` (`Extensions/ForwardedHeadersExtensions.cs`).
- A request body is limited to 1 MB. An endpoint that accepts files raises the limit for itself.
- The JSON contract leaves out the members that a read model inherits from the UI base model (`Extensions/JsonTypeInfoExtensions.cs`).
- Migrations run at startup in Development only. Other environments apply them in a deployment step under a schema-owner identity, and the API connects with a data-only role.
- The OpenAPI document is served in Development only. The build still writes it for client generation.
- List endpoints return one page. The page size defaults to 20 and is capped at 100 by the server (`PagingLimits`).

- `/health` is liveness and does no I/O. `/health/ready` also checks the database. Both are answered before the host filter, because an orchestrator probes an IP address.
- The OpenAPI document is written to `openapi/{ApplicationName}.Service.Api.json` on Debug builds. The Kiota client in `{ApplicationName}.Clients/Api/` is regenerated from it and committed. Set `{ApplicationName}GenerateApiClient=false` to skip regeneration.
- The connection string is `ConnectionStrings:{applicationname}-db`. Outside Development it must come from the environment or a secret store; it is not in `appsettings.Production.json`.
{{#if postgres}}
- A connection to a PostgreSQL server on another machine uses `SSL Mode=VerifyFull` unless the connection string sets an SSL mode.
{{/if}}
- Response compression is off. It is an opt-in: enabling it on responses that combine secrets with request-reflected input exposes them to BREACH-style attacks.
