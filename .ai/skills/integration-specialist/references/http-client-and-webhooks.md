# Typed HTTP Clients & Webhooks

The typed-client interface/implementation/registration trio with the standard resilience handler, plus the webhook receiver endpoint and its signature-validating processor. Load this when integrating a third-party REST API or receiving webhooks.

## Typed HTTP Client Pattern

### Define Client Interface
```csharp
// File: {ApplicationName}.Domains.Abstractions/IExternalApiClient.cs
namespace {ApplicationName}.Domains.Abstractions;

public interface IExternalApiClient
{
    Task<ExternalUser> GetUserAsync(string userId, CancellationToken cancellationToken = default);
    Task<ExternalData> GetDataAsync(string dataId, CancellationToken cancellationToken = default);
    Task<CreateExternalResourceResponse> CreateResourceAsync(
        CreateExternalResourceRequest request,
        CancellationToken cancellationToken = default);
}
```

### Implement Typed Client
```csharp
// File: {ApplicationName}.Infrastructure.ExternalServices/ExternalApiClient.cs
namespace {ApplicationName}.Infrastructure.ExternalServices;

using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using {ApplicationName}.Domains.Abstractions;

public class ExternalApiClient(
    HttpClient httpClient,
    ILogger<ExternalApiClient> logger
) : IExternalApiClient
{
    public async Task<ExternalUser> GetUserAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        logger.LogDebug("Fetching user {UserId} from external API", userId);

        try
        {
            var response = await httpClient.GetAsync(
                $"/users/{Uri.EscapeDataString(userId)}",
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var user = await response.Content.ReadFromJsonAsync<ExternalUser>(
                cancellationToken: cancellationToken);

            if (user is null)
                throw new InvalidOperationException("Failed to deserialize user response");

            logger.LogInformation("Successfully fetched user {UserId}", userId);

            return user;
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(
                ex,
                "HTTP request failed while fetching user {UserId}",
                userId);
            throw new ExternalApiException("Failed to fetch user from external API", ex);
        }
        catch (TaskCanceledException ex)
        {
            logger.LogError(
                ex,
                "Request timed out while fetching user {UserId}",
                userId);
            throw new ExternalApiException("External API request timed out", ex);
        }
    }

    public async Task<CreateExternalResourceResponse> CreateResourceAsync(
        CreateExternalResourceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        logger.LogDebug("Creating external resource: {ResourceName}", request.Name);

        try
        {
            var response = await httpClient.PostAsJsonAsync(
                "/resources",
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<CreateExternalResourceResponse>(
                cancellationToken: cancellationToken);

            if (result is null)
                throw new InvalidOperationException("Failed to deserialize response");

            logger.LogInformation(
                "Successfully created external resource with ID {ResourceId}",
                result.ResourceId);

            return result;
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Failed to create external resource");
            throw new ExternalApiException("Failed to create resource in external API", ex);
        }
    }
}
```

### Register Typed Client with Resilience
```csharp
// Program.cs
builder.Services.AddHttpClient<IExternalApiClient, ExternalApiClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ExternalApi:BaseUrl"]!);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.DefaultRequestHeaders.Add("User-Agent", "{ApplicationName}/1.0");
    client.Timeout = TimeSpan.FromSeconds(30);
})
.AddStandardResilienceHandler(options =>
{
    // Retry configuration
    options.Retry.MaxRetryAttempts = 3;
    options.Retry.Delay = TimeSpan.FromSeconds(1);
    options.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
    options.Retry.UseJitter = true;

    // Circuit breaker configuration
    options.CircuitBreaker.FailureRatio = 0.5;
    options.CircuitBreaker.MinimumThroughput = 10;
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
    options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(30);

    // Timeout configuration
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(60);
});
```

## Webhook Implementation

The sender signs `{timestamp}.{raw body}` with HMAC-SHA256, sends the timestamp in `X-Timestamp` and the lowercase hex digest in `X-Signature`. Confirm the provider's exact scheme before relying on it.

### Webhook Receiver Endpoint
```csharp
// File: {ApplicationName}.Services/Endpoints/WebhookEndpoints.cs
namespace {ApplicationName}.Services.Endpoints;

using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

public static class WebhookEndpoints
{
    // Largest webhook body accepted. Provider payloads are small; anything bigger is refused before it is buffered.
    private const int MaxBodyBytes = 64 * 1024;

    public static void MapWebhookEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/webhooks")
            .WithTags("Webhooks");

        group.MapPost("/external-service", async (
            HttpRequest request,
            [FromHeader(Name = "X-Timestamp")] string timestamp,
            [FromHeader(Name = "X-Signature")] string signature,
            IWebhookProcessor processor,
            ILogger<Program> logger,
            CancellationToken cancellationToken) =>
        {
            // Read the raw bytes first: the signature covers exactly what the sender transmitted. The read stops one
            // byte past the limit, whether or not the sender declared a length.
            var buffer = new byte[MaxBodyBytes + 1];
            var length = 0;
            int read;
            while (length < buffer.Length
                && (read = await request.Body.ReadAsync(buffer.AsMemory(length), cancellationToken)) > 0)
            {
                length += read;
            }

            if (length > MaxBodyBytes)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

            var rawBody = buffer.AsSpan(0, length).ToArray();

            // Validate the timestamp window and the HMAC over timestamp + raw body
            if (!processor.ValidateSignature(rawBody, timestamp, signature))
            {
                logger.LogWarning("Invalid webhook signature received");
                return Results.Unauthorized();
            }

            var payload = JsonSerializer.Deserialize<ExternalServiceWebhookPayload>(rawBody);
            if (payload is null)
                return Results.BadRequest();

            // Store the event, then acknowledge (< 3 seconds). A BackgroundService reads the stored events and calls
            // ProcessWebhookAsync in its own scope. Task.Run would lose the event on a restart, and the request's
            // DataContext is disposed before the work ends.
            // A repeat of an event id is acknowledged without a second store.
            if (!await processor.StoreWebhookAsync(payload, cancellationToken))
                logger.LogInformation("Webhook event {EventId} was already received", payload.EventId);

            return Results.Ok(new { received = true });
        })
        .AllowAnonymous()
        .WithName("ReceiveExternalServiceWebhook")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status413PayloadTooLarge)
        .WithOpenApi();
    }
}
```

### Webhook Processor
```csharp
// File: {ApplicationName}.Infrastructure.Webhooks/WebhookProcessor.cs
namespace {ApplicationName}.Infrastructure.Webhooks;

using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

public interface IWebhookProcessor
{
    bool ValidateSignature(byte[] rawBody, string timestamp, string signature);
    /// <summary>
    /// Stores the event for processing. Returns false when the event id was already received.
    /// </summary>
    Task<bool> StoreWebhookAsync(ExternalServiceWebhookPayload payload, CancellationToken cancellationToken);
    Task ProcessWebhookAsync(ExternalServiceWebhookPayload payload);
}

public class WebhookProcessor(
    IConfiguration configuration,
    DataContext dataContext,
    ILogger<WebhookProcessor> logger
) : IWebhookProcessor
{
    private readonly string _webhookSecret = configuration["ExternalService:WebhookSecret"]
        ?? throw new InvalidOperationException("Webhook secret not configured");

    public bool ValidateSignature(byte[] rawBody, string timestamp, string signature)
    {
        // Replay window: reject timestamps more than five minutes away from now
        if (!long.TryParse(timestamp, out var unixSeconds))
            return false;

        var age = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        if (age.Duration() > TimeSpan.FromMinutes(5))
            return false;

        // Signed content: "{timestamp}." followed by the raw body bytes
        var prefix = Encoding.UTF8.GetBytes($"{timestamp}.");
        byte[] signedContent = [.. prefix, .. rawBody];

        var secretBytes = Encoding.UTF8.GetBytes(_webhookSecret);
        var expected = HMACSHA256.HashData(secretBytes, signedContent);

        Span<byte> provided = stackalloc byte[expected.Length];
        if (Convert.FromHexString(signature, provided, out _, out var written) != OperationStatus.Done
            || written != expected.Length)
            return false;

        // Constant-time comparison: no early exit on the first differing byte
        return CryptographicOperations.FixedTimeEquals(expected, provided);
    }

    public async Task<bool> StoreWebhookAsync(ExternalServiceWebhookPayload payload, CancellationToken cancellationToken)
    {
        // De-duplicate on the sender's event id: a retry of an event already received or processed is not stored again
        if (await WasReceivedAsync(payload.EventId, cancellationToken))
            return false;

        dataContext.PendingWebhooks.Add(new PendingWebhook
        {
            EventId = payload.EventId,
            Payload = JsonSerializer.Serialize(payload),
            ReceivedAt = DateTimeOffset.UtcNow
        });

        try
        {
            await dataContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Two retries of one event can race past the check above. The unique index on PendingWebhooks.EventId
            // admits one row, so the loser finds the event stored. Configure that index in the entity mapping.
            if (await WasReceivedAsync(payload.EventId, cancellationToken))
                return false;

            // Any other database error is a failure: it is not acknowledged, so the sender retries the event
            throw;
        }
    }

    private async Task<bool> WasReceivedAsync(string eventId, CancellationToken cancellationToken) =>
        await dataContext.PendingWebhooks.AnyAsync(w => w.EventId == eventId, cancellationToken)
        || await dataContext.ProcessedWebhooks.AnyAsync(w => w.EventId == eventId, cancellationToken);

    public async Task ProcessWebhookAsync(ExternalServiceWebhookPayload payload)
    {
        logger.LogInformation(
            "Processing webhook event {EventType} with ID {EventId}",
            payload.EventType, payload.EventId);

        // Check idempotency
        var existing = await dataContext.ProcessedWebhooks
            .FirstOrDefaultAsync(w => w.EventId == payload.EventId);

        if (existing is not null)
        {
            logger.LogWarning(
                "Webhook event {EventId} already processed, skipping",
                payload.EventId);
            return;
        }

        // Process based on event type
        switch (payload.EventType)
        {
            case "user.created":
                await HandleUserCreatedAsync(payload);
                break;

            case "user.updated":
                await HandleUserUpdatedAsync(payload);
                break;

            case "user.deleted":
                await HandleUserDeletedAsync(payload);
                break;

            default:
                logger.LogWarning(
                    "Unknown webhook event type: {EventType}",
                    payload.EventType);
                break;
        }

        // Record as processed
        await dataContext.ProcessedWebhooks.AddAsync(new ProcessedWebhook
        {
            EventId = payload.EventId,
            EventType = payload.EventType,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        await dataContext.SaveChangesAsync();

        logger.LogInformation(
            "Successfully processed webhook event {EventId}",
            payload.EventId);
    }

    private async Task HandleUserCreatedAsync(ExternalServiceWebhookPayload payload)
    {
        // Handle user created event
        logger.LogDebug("Handling user.created event");
        // Implementation...
    }

    private async Task HandleUserUpdatedAsync(ExternalServiceWebhookPayload payload)
    {
        // Handle user updated event
        logger.LogDebug("Handling user.updated event");
        // Implementation...
    }

    private async Task HandleUserDeletedAsync(ExternalServiceWebhookPayload payload)
    {
        // Handle user deleted event
        logger.LogDebug("Handling user.deleted event");
        // Implementation...
    }
}
```
