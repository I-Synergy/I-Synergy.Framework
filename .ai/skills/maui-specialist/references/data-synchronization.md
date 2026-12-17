# Data Synchronization (Dotmim.Sync)
Offline-to-server sync with Dotmim.Sync: setup, conflict handling and sync triggers. Load this when implementing or debugging data synchronization.

### Sync Service
```csharp
// File: Services/SyncService.cs
using Dotmim.Sync;
using Dotmim.Sync.Sqlite;
using Dotmim.Sync.Web.Client;

namespace {ApplicationName}.Mobile.Services;

public interface ISyncService
{
    Task<bool> SyncDataAsync();
    bool IsOnline { get; }
}

public class SyncService(
    IConnectivity connectivity,
    ILogger<SyncService> logger
) : ISyncService
{
    public bool IsOnline => connectivity.NetworkAccess == NetworkAccess.Internet;

    public async Task<bool> SyncDataAsync()
    {
        if (!IsOnline)
        {
            logger.LogWarning("Cannot sync: offline");
            return false;
        }

        try
        {
            logger.LogInformation("Starting data synchronization");

            // Read the token from secure storage; never hard-code or log it
            var accessToken = await SecureStorage.Default.GetAsync("access_token");
            if (string.IsNullOrEmpty(accessToken))
            {
                logger.LogWarning("Cannot sync: not signed in");
                return false;
            }

            // Send the token as Authorization: Bearer on every sync request. Confirm how the pinned
            // Dotmim.Sync version accepts headers or an HttpClient for WebRemoteOrchestrator.
            var serverOrchestrator = new WebRemoteOrchestrator("https://your-api.com/sync");

            var clientProvider = new SqliteSyncProvider(
                Path.Combine(FileSystem.AppDataDirectory, "{ApplicationName}.db"));

            var agent = new SyncAgent(clientProvider, serverOrchestrator);

            var tables = new string[] { "{entities}", "{childEntities}" };
            var setup = new SyncSetup(tables);

            var result = await agent.SynchronizeAsync(setup);

            logger.LogInformation(
                "Sync completed: {TotalChangesDownloaded} downloaded, {TotalChangesUploaded} uploaded",
                result.TotalChangesDownloaded, result.TotalChangesUploaded);

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during synchronization");
            return false;
        }
    }
}
```

The sync endpoint must reject anonymous requests and must scope every table to the caller's own rows, using a server-side `SyncFilter` keyed on the authenticated user or tenant. A client-side filter is not a security control.

