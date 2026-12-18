using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Sample.Api.Endpoints;

/// <summary>
/// Minimal API endpoint that writes one log entry per level, for exercising the telemetry pipeline.
/// </summary>
public static class TelemetryEndpoints
{
    /// <summary>
    /// Maps the endpoint <c>GET /Telemetry</c>.
    /// </summary>
    /// <param name="app">The route builder.</param>
    public static void MapTelemetryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/Telemetry", Get)
            .WithTags("Telemetry")
            .WithSummary("Write one log entry per level and return 200")
            .Produces(StatusCodes.Status200OK);
    }

    [SuppressMessage("SonarAnalyzer.CSharp", "S6664", Justification = "Intentional: this sample writes exactly one entry per log level to exercise the telemetry pipeline.")]
    private static Ok Get([FromServices] ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger(typeof(TelemetryEndpoints).FullName!);
        logger.LogInformation("Information: TelemetryController.Get called");
        logger.LogWarning("Warning: TelemetryController.Get called");
        logger.LogError(new NotImplementedException("Get"), "Error: TelemetryController.Get called");
        logger.LogCritical(new InvalidOperationException("Get"), "Critical: TelemetryController.Get called");
        logger.LogTrace("Trace: TelemetryController.Get called");
        logger.LogDebug("Debug: TelemetryController.Get called");

        return TypedResults.Ok();
    }
}
