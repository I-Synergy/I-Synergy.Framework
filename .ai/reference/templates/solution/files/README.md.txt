# {ApplicationName}

Solution scaffolded from the .NET template.

## Layout

| Folder | Projects | Role |
|---|---|---|
| `src/{ApplicationName}.Common` | Constants, enumerations, converters, shared models | Shared types, no dependency on other solution projects |
| `src/{ApplicationName}.Resources` | Localized strings | Resource lookup |
| `src/{ApplicationName}.Entities` | Persistence entities and their EF Core mapping | Database shape |
| `src/{ApplicationName}.Models` | Read models and request bodies | Data crossing the API boundary |
| `src/{ApplicationName}.Data` | `IDataContext` abstraction | Data access contract |
| `src/{ApplicationName}.Data.<Provider>` | `DataContext`, design-time factory, startup migration | Provider implementation |
| `src/{ApplicationName}.Domains` | CQRS handlers | Use cases |
| `src/{ApplicationName}.Services` | Endpoint mappings | HTTP surface |
| `src/{ApplicationName}.Service.Api` | ASP.NET Core host | Runs the API |
| `src/{ApplicationName}.Clients` | Kiota-generated client | Client for the API |
| `tests/` | Test projects per layer | Automated tests |

## Before you expose it

The API and the web head bind to localhost only: no external endpoints are declared. Outside Development each host
**refuses to start** until these settings are made. The scaffold sets none of them.

| Setting | Value |
|---|---|
| `AllowedHosts` | The host names clients use, separated by semicolons. Empty and `*` are refused. Include the internal name under which the web head reaches the API. Health probes work on any name. |
| `AuthorizationOptions.FallbackPolicy` | A default authorization policy, with a registered authentication scheme that can serve it. Add one before a host is reachable outside a trusted network. |
| `Security:AllowAnonymous` | `true`, instead of a policy, to allow anonymous callers on purpose. |

A host behind a reverse proxy or ingress also needs `ForwardedHeaders:KnownProxies` (addresses) or
`ForwardedHeaders:KnownNetworks` (CIDR ranges), separated by semicolons. Without them the forwarded headers are ignored,
also when the platform sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, and all callers behind the proxy share one rate limit.
Trust only addresses that no client can connect from.

Rate limiting (per caller, 429 with `Retry-After`), a request body limit of 1 MB, security headers, HTTPS and HSTS are
configured. The OpenAPI document is served in Development only.

## Package lock files

Every restore writes `packages.lock.json` next to each project, with the version and content hash of every package. Commit
these files after the first build, and again after a package change. In CI, restore with
`dotnet restore --locked-mode`: it fails when a package differs from the lock file. The AppHost and the MAUI head have no
lock file, because their packages differ per operating system.

## Common tasks

- Build: `dotnet build {ApplicationName}.slnx`
{{#if maui}}
- Test, after a build: `dotnet test --test-modules "tests/**/bin/Debug/net11.0/{ApplicationName}.*.Tests.dll"`. Testing the
  solution file does not work: the SDK asks for a device to run the MAUI head on.
{{/if}}
{{#if !maui}}
- Test: `dotnet test {ApplicationName}.slnx`
{{/if}}
- Create the first migration (no migrations are shipped):
  `dotnet ef migrations add Initial --project src/{ApplicationName}.Data.<Provider> --startup-project src/{ApplicationName}.Data.<Provider>`
- Apply migrations outside Development: build a bundle with `dotnet ef migrations bundle` and run it in the deployment
  step under a schema-owner identity. The API runs migrations at startup in Development only, and its connection
  string is a data-only role.
- Design-time connection string: set `DESIGN_TIME_CONNECTION_STRING` in the environment. The factory carries no credentials.
