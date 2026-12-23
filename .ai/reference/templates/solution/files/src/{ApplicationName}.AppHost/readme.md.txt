# {ApplicationName}.AppHost

.NET Aspire orchestration host. It starts the database, the API and, when selected, the web and MAUI heads, and wires their references and health checks.

Before the first run, set the database password once per machine. It is stored in the user secrets store and is never committed:

```
aspire secret set Parameters:{applicationname}-database-password <password>
```

Run with `aspire run` from the repository root, or `dotnet run --project src/{ApplicationName}.AppHost`. The dashboard is at the address the console prints.

## Before you publish

- The published database server accepts no connections: the default rule that admits every Azure subscription is removed in `Program.cs`. Give the API access with a private endpoint or virtual network integration, or with a firewall rule for its own outbound addresses.
- Set `AllowedHosts` on every host, and `ForwardedHeaders:KnownProxies` or `ForwardedHeaders:KnownNetworks` behind an ingress (see `README.md` in the solution root). Publishing sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, which has no effect without them.
- The database image is pinned by digest. Update the digest regularly, because a pinned image gets no security fixes by itself.
