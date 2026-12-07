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
services.AddAzureKeyVaultIntegration("https://contoso-vault.vault.azure.net/");
```

Without a credential the provider uses `DefaultAzureCredential`, which probes several sources at run time and is not trim- or AOT-safe. For Native AOT, pass an explicit credential:

<!-- example: key-vault.azure.credential -->
```csharp
services.AddAzureKeyVaultIntegration(
    "https://contoso-vault.vault.azure.net/",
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
- The token comes from `KeyVaultOptions:Token` when it is non-empty; otherwise it comes from the state file in `StateDirectory`. Bind `Token` from an environment variable (for example `KeyVaultOptions__Token`). The library does not read `VAULT_TOKEN` itself.
- `StateDirectory` is relative to the working directory. A leading `~/` is expanded; `~\` is not.
- Use a static token only for local development, and keep it out of source control and backups. The library supports no AppRole or Kubernetes login.

### ASP.NET Core Data Protection keys

Data Protection keys can be stored in OpenBao KV v2 at `{mountPoint}/{keyPath}/{friendlyName}`. This takes the token as a plain argument, so pass it from configuration or an environment variable, never a literal:

<!-- example: key-vault.dataprotection -->
```csharp
services.AddDataProtection()
    .PersistKeysToOpenBao("https://openbao.example.com:8200", vaultToken, keyPath: "isynergy/dataprotection", mountPoint: "secret");
```

## Operations

`IKeyVaultService` takes a `path` and a `mountPoint`. For OpenBao the mount point is the KV v2 mount (for example `secret`). For Azure it is a name prefix (see the table below).

- `GetSecretAsync(path, mountPoint, cancellationToken)` returns `IDictionary<string, string?>`.
- `SetSecretAsync(path, data, mountPoint, cancellationToken)` writes a `IDictionary<string, object>`.
- `ListPathsAsync(path, mountPoint, cancellationToken)` returns the child paths as `IReadOnlyList<string>`.

<!-- example: key-vault.operations -->
```csharp
IDictionary<string, string?> secret = await keyVault.GetSecretAsync("app/smtp", "secret", cancellationToken);
await keyVault.SetSecretAsync("app/smtp", new Dictionary<string, object> { ["password"] = password }, "secret", cancellationToken);
IReadOnlyList<string> paths = await keyVault.ListPathsAsync("app", "secret", cancellationToken);
```

## Behavior that surprises

- A missing secret throws the vault's HTTP error. `GetSecretAsync` never returns an empty dictionary for a missing path.
- Values are strings. Read them as `string?`; convert in your code.
- Azure does not round-trip `SetSecretAsync` and `GetSecretAsync` (see the table). Azure `GetSecretAsync` reads one secret named `{mountPoint}--{path}` with dashes for slashes, and returns it under the key `value` only. Azure `SetSecretAsync` writes one secret per key, named `{mountPoint}--{path}-{key}`. Reading a value you set through this service therefore fails or returns the wrong secret on Azure. Use the `SecretClient` that the registration puts in DI, with the names `set` wrote, until the library is fixed.
- Azure secret names allow only letters, digits and dashes. Paths that contain other characters are rejected by the service, and `a/b` and `a-b` map to the same secret name.
- Azure `ListPathsAsync` throws `NotSupportedException`.
- Azure `SetSecretAsync` writes key by key. A failure part way leaves the earlier keys written.
- OpenBao reads the token once, when `IKeyVaultService` is first resolved, and never renews it. After the token expires, calls fail until the process restarts.
- Options are a snapshot. Changes to `KeyVaultOptions` or `VaultStateOptions` take effect after a restart.
- `CancellationToken` stops the wait on OpenBao; the request already sent may still complete on the server.
- Data Protection key storage logs and skips failures. If the vault cannot be listed, or a key cannot be read, the library logs a warning (`Failed to list data protection keys` or `Failed to read data protection key`) and continues without that key. Data Protection may then create a new key. Check the logs for these warnings after any vault outage, before relying on existing protected data.

## Provider differences

| Topic | Azure | OpenBao |
|---|---|---|
| Configuration | Vault URI and credential in code | `KeyVaultOptions` and `VaultStateOptions` sections |
| Authentication | Identity only: explicit credential, else `DefaultAzureCredential` | Static token from configuration or the state file |
| Mount point | Name prefix `{mountPoint}--{path}` | KV v2 mount |
| Get returns | `{"value": ...}` for the mapped name | The secret's fields |
| Set and Get round-trip | No (see above) | Yes |
| List | Not supported | Supported |
| Native AOT | Compatible with an explicit credential | No claim |
