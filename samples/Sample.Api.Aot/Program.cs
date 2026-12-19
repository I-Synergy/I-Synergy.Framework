using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Sample.Api.Aot.Data;
using Sample.Api.Aot.Endpoints;
using Sample.Api.Aot.Serialization;
using System.Threading.RateLimiting;

// The slim builder skips the defaults that the full builder adds for MVC, OpenAPI and telemetry.
var builder = WebApplication.CreateSlimBuilder(args);

// Source-generated JSON metadata: serialization does not use the reflection-based serializer.
builder.Services.ConfigureDefaultJsonSerialization(SampleApiAotJsonContext.Default);

// Data Annotations on the request models are checked by the built-in minimal API validation.
builder.Services.AddValidation();

// Thread-safe in-memory data for the item endpoints.
builder.Services.AddSingleton<ItemStore>();

builder.Services
    .AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

// MapDefaultHealthEndpoints applies the "HealthChecks" output cache and request timeout policies,
// which this helper registers.
builder.Services.AddDefaultHealthPolicies();

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("api", config =>
    {
        config.PermitLimit = 1000;
        config.Window = TimeSpan.FromMinutes(1);
        config.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        config.QueueLimit = 0;
    });
});

var app = builder.Build();

app.UseHttpsRedirection();
app.UseOutputCache();
app.UseRequestTimeouts();
app.UseRateLimiter();

app.MapWeatherForecastEndpoints();
app.MapItemEndpoints();
app.MapDefaultHealthEndpoints();

await app.RunAsync();
