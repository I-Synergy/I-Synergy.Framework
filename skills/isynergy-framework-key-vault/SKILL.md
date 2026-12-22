---
name: isynergy-framework-key-vault
description: "I-Synergy Framework: Use when a project reads, writes or lists secrets through ISynergy.Framework.KeyVault with Azure Key Vault (ISynergy.Framework.KeyVault.Azure) or OpenBao / HashiCorp Vault (ISynergy.Framework.KeyVault.OpenBao), or stores ASP.NET Core Data Protection keys in OpenBao. Typical requests - register a vault, IKeyVaultService, GetSecretAsync, SetSecretAsync, ListPathsAsync, AddAzureKeyVaultIntegration, AddOpenBaoKeyVaultIntegration, PersistKeysToOpenBao, KeyVaultOptions, VaultStateOptions, the vault token, or vault errors."
---

# Key Vault

## Packages

- `ISynergy.Framework.KeyVault`: abstractions and options only (`IKeyVaultService`, `IVaultTokenProvider`, `KeyVaultOptions`, `VaultStateOptions`). It registers nothing.
- `ISynergy.Framework.KeyVault.Azure`: Azure Key Vault secrets through `SecretClient`. Registers `IKeyVaultService` and a `SecretClient`.
- `ISynergy.Framework.KeyVault.OpenBao`: OpenBao (or HashiCorp Vault) KV v2 through VaultSharp. Registers `IKeyVaultService` and `IVaultTokenProvider`, and adds a Data Protection key store.

Install one provider. Targets net10.0 and net11.0. The Azure provider is marked AOT-compatible only with an explicit credential. The OpenBao provider makes no AOT or trimming claim.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). Check the installed package's CHANGELOG entry before relying on a detail below.

Unreleased breaking change: the vault-state root-token fallback is now off by default. Earlier versions read the root token from `vault-state.json` silently. Now the file is read only when `VaultStateOptions:AllowRootTokenFallback` is `true` and the environment is `Development` (`DOTNET_ENVIRONMENT` or `ASPNETCORE_ENVIRONMENT`). Any other case throws `InvalidOperationException`, and a warning is logged when the file is read. Use AppRole (below) in other environments.

Unreleased breaking change: the public `KeyVaultOptions.Token` property is removed. Code that sets `Token` in code no longer compiles. Set `KeyVaultOptions:Token` in configuration instead (user secrets, environment variables). The configuration key still works.

## Register

Usings for the snippets below:

<!-- example: key-vault.usings -->
```csharp
using Azure.Identity;
using ISynergy.Framework.KeyVault.Abstractions.Services;
using ISynergy.Framework.KeyVault.Azure.Extensions;
using ISynergy.Framework.KeyVault.OpenBao.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
```

### Azure Key Vault

Azure takes the vault URI and a credential. It has no configuration section and no connection-string fallback.

<!-- example: key-vault.azure.registration -->
```csharp
services.AddAzureKeyVaultIntegration(vaultUri);
```

Without a credential the provider uses `DefaultAzureCredential`, which probes several sources at run time and is not trim- or AOT-safe. For Native AOT, pass an explicit credential:

<!-- example: key-vault.azure.credential -->
```csharp
services.AddAzureKeyVaultIntegration(
    vaultUri,
    new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
```

The vault URI is read when the `SecretClient` is first resolved. A bad URI fails then, not at registration.

### OpenBao

OpenBao reads the `KeyVaultOptions` and `VaultStateOptions` sections:

```json
{
  "KeyVaultOptions": {
    "Uri": "https://openbao.example.com:8200"
  },
  "VaultStateOptions": {
    "StateDirectory": ".secrets/vault-state"
  }
}
```

<!-- example: key-vault.openbao.registration -->
```csharp
services.AddOpenBaoKeyVaultIntegration(configuration);
```

- `KeyVaultOptions:Uri` is required. An empty value throws `InvalidOperationException` when `IKeyVaultService` is first resolved.
- Authentication order: AppRole when `KeyVaultOptions:AppRoleRoleId` is set (`KeyVaultOptions:AppRoleSecretId` is then required, and the mount path defaults to `approle`); otherwise `KeyVaultOptions:Token` when it is non-empty; otherwise the root token in the state file, only when `VaultStateOptions:AllowRootTokenFallback` is `true` and the environment is `Development`. Bind `Token` and `AppRoleSecretId` from environment variables (for example `KeyVaultOptions__Token`). The library does not read `VAULT_TOKEN` itself.
- AppRole is the production choice. The client logs in through `auth/{AppRoleMountPath}/login` with VaultSharp, which also renews the client token. Turning on `AllowRootTokenFallback` in production is refused on purpose.
- `StateDirectory` is relative to the working directory. A leading `~/` or `~\` is expanded to the user profile.
- Use a static token only for local development, and keep it out of source control and backups. Kubernetes login is not supported.

### ASP.NET Core Data Protection keys

Data Protection keys can be stored in OpenBao KV v2 at `{mountPoint}/{keyPath}/{friendlyName}`. This takes the token as a plain argument, so pass it from configuration or an environment variable, never a literal:

<!-- example: key-vault.dataprotection -->
```csharp
services.AddDataProtection()
    .PersistKeysToOpenBao(openBaoUri, vaultToken, keyPath: "isynergy/dataprotection", mountPoint: SecretMountPoint);
```

## Operations

`IKeyVaultService` takes a `path` and a `mountPoint`. For OpenBao the mount point is the KV v2 mount (for example `secret`). For Azure it is a name prefix (see the table below).

- `GetSecretAsync(path, mountPoint, cancellationToken)` returns `IDictionary<string, string?>`.
- `SetSecretAsync(path, data, mountPoint, cancellationToken)` writes a `IDictionary<string, object>`.
- `ListPathsAsync(path, mountPoint, cancellationToken)` returns the child paths as `IReadOnlyList<string>`.

<!-- example: key-vault.operations -->
```csharp
await keyVault.GetSecretAsync("app/smtp", SecretMountPoint, cancellationToken);
await keyVault.SetSecretAsync("app/smtp", new Dictionary<string, object> { ["password"] = password }, SecretMountPoint, cancellationToken);
await keyVault.ListPathsAsync("app", SecretMountPoint, cancellationToken);
```

## Behavior that surprises

- A missing secret throws the vault's HTTP error. `GetSecretAsync` never returns an empty dictionary for a missing path.
- Values are strings. Read them as `string?`; convert in your code.
- Azure `SetSecretAsync` writes one secret per key, named `{mountPoint}--{path}-{key}`, with dashes for slashes, and tags it with `isynergy-mount`, `isynergy-path` and `isynergy-key`. `GetSecretAsync` returns a tagged field only for the exact path it was written for, so a value you set comes back under its key and sibling paths (`app/db`, `app-db`) do not leak into `app`. A secret stored under `{mountPoint}--{path}` alone (written by earlier versions) is returned under `value`, only when it carries none of those tags; a tagged secret under that name is a field of another path, and the read fails with `RequestFailedException` (404).
- Secrets written by earlier versions have no tags. They are matched by name prefix, so a `GetSecretAsync` on `app` can still return a field of `app/db` (under the key `db-...`) until that field is written again. Rewriting a field adds the tags. The name format itself is unchanged, so existing secrets stay readable.
- `SetSecretAsync` refuses to overwrite a tagged field that belongs to a different path or key (`ArgumentException`). Writing an untagged legacy field is allowed. The check reads the existing secret, so a caller without read permission skips it.
- Azure rejects, before any call, path or key segments that make names ambiguous: empty segments, `--`, a leading or trailing dash, and a key containing `/`. `SetSecretAsync` validates all keys before it writes the first one.
- Azure secret names allow only letters, digits and dashes, up to 127 characters. Paths that produce any other name throw `ArgumentException` before a call is made.
- Azure `ListPathsAsync` throws `NotSupportedException`.
- Azure `SetSecretAsync` writes key by key. A failure part way leaves the earlier keys written.
- OpenBao validates `path` and `mountPoint` before a request: empty, `.` and `..` segments (so also a leading or trailing slash) and the characters `%`, `?`, `#`, `\` and control characters throw `ArgumentException`. `ListPathsAsync` also accepts an empty path (the root) and one trailing slash.
- OpenBao reads the token once, when `IKeyVaultService` is first resolved, and never renews it. After the token expires, calls fail until the process restarts. Renewal is a feature that is not built yet.
- Options are a snapshot. Changes to `KeyVaultOptions` or `VaultStateOptions` take effect after a restart.
- `CancellationToken` stops the wait on OpenBao; the request already sent may still complete on the server.
- Data Protection key storage fails loudly. If the key list cannot be read, a key cannot be read, or a stored key is missing its XML or is not valid XML, the start-up that resolves Data Protection throws `InvalidOperationException`. No partial key set is returned, because Data Protection would create a new key and existing protected data would become unreadable. A key path that does not exist yet means no keys.

## Provider differences

| Topic | Azure | OpenBao |
|---|---|---|
| Configuration | Vault URI and credential in code | `KeyVaultOptions` and `VaultStateOptions` sections |
| Authentication | Identity only: explicit credential, else `DefaultAzureCredential` | AppRole (preferred), a static token from configuration, or the state file (Development only, opt-in) |
| Mount point | Name prefix `{mountPoint}--{path}` | KV v2 mount |
| Get returns | The enabled fields written for that exact path; untagged legacy fields by name prefix; `value` for a legacy path-only secret | The secret's fields |
| Set and Get round-trip | Yes | Yes |
| List | Not supported | Supported |
| Native AOT | Compatible with an explicit credential | No claim |
