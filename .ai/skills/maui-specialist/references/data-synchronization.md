# Data Synchronization (Dotmim.Sync)
Offline-to-server sync with Dotmim.Sync: setup, conflict handling and sync triggers. Load this when implementing or debugging data synchronization.

### Sync Service
```csharp
// File: Services/SyncService.cs
using Dotmim.Sync;
using Dotmim.Sync.Sqlite;
using Dotmim.Sync.Web.Client;
using System.Net.Http.Headers;

namespace {ApplicationName}.Mobile.Services;

public interface ISyncService
{
    Task<bool> SyncDataAsync();
    bool IsOnline { get; }
}

public class SyncService(
    IConnectivity connectivity,
    IHttpClientFactory httpClientFactory,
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

            // The orchestrator sends every sync request through this client, so each one carries the token
            var httpClient = httpClientFactory.CreateClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            var serverOrchestrator = new WebRemoteOrchestrator("https://your-api.com/sync", client: httpClient);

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

The sync endpoint must reject anonymous requests and must scope every table to the caller's own rows. A client-side filter is not a security control.

```csharp
// API Program.cs. AddSyncServer needs AddDistributedMemoryCache() and AddSession(), and app.UseSession().
var setup = new SyncSetup("{entities}", "{childEntities}");
setup.Filters.Add("{entities}", "UserId");      // both tables carry the owner's id
setup.Filters.Add("{childEntities}", "UserId");
builder.Services.AddSyncServer(new SqlSyncProvider(connectionString), setup);

app.MapPost("/sync", async (HttpContext context, WebServerAgent agent, CancellationToken cancellationToken) =>
{
    if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        return Results.Unauthorized();

    // Overwrite whatever the client sent: the filter value comes from the token
    agent.OnHttpGettingRequest(args =>
        args.Context.Parameters = new SyncParameters(new SyncParameter("UserId", userId)));

    await agent.HandleRequestAsync(context, token: cancellationToken);
    return Results.Empty;
}).RequireAuthorization();
```

The filter limits what a device downloads. It does not check uploads: the server must also refuse an uploaded row whose owner, in the upload or in the stored row with that key, is not the caller.

