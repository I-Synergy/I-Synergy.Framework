using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http.HttpResults;
using Sample.Api.Models;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Sample.Api.Endpoints;

/// <summary>
/// Minimal API endpoint that returns a sample forecast, with a trace span and a request counter.
/// </summary>
public static class WeatherForecastEndpoints
{
    private static readonly string[] Summaries =
    [
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    ];

    // Created once. The controller created a new ActivitySource and Meter on every request.
    private static readonly ActivitySource ActivitySource = new("MyWebService");
    private static readonly Meter Meter = new("MyWebService.Metrics");
    private static readonly Counter<long> RequestCounter =
        Meter.CreateCounter<long>("weather.requests", "Requests", "Number of weather requests");

    /// <summary>
    /// Maps the endpoint <c>GET /WeatherForecast</c>.
    /// </summary>
    /// <param name="app">The route builder.</param>
    public static void MapWeatherForecastEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/WeatherForecast", Get)
            .WithTags("WeatherForecast")
            .WithSummary("Get a five-day sample forecast")
            .Produces<WeatherForecast[]>(StatusCodes.Status200OK);
    }

    private static Ok<WeatherForecast[]> Get(
        [FromServices] ILoggerFactory loggerFactory,
        HttpContext httpContext)
    {
        var logger = loggerFactory.CreateLogger(typeof(WeatherForecastEndpoints).FullName!);
        // Create a span for this operation
        using var activity = ActivitySource.StartActivity("GetWeatherForecasts");

        try
        {
            // Record a request metric
            RequestCounter.Add(1);

            // Add tags to the current activity
            activity?.SetTag("user.id", httpContext.User.Identity?.Name ?? "anonymous");

            // Log the operation
            logger.LogInformation("Weather forecast requested");

            // Perform the operation
            var forecast = Enumerable.Range(1, 5).Select(index =>
                new WeatherForecast
                {
                    Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                    TemperatureC = Random.Shared.Next(-20, 55),
                    Summary = Summaries[Random.Shared.Next(Summaries.Length)]
                })
                .ToArray();

            // Mark the activity as successful
            activity?.SetStatus(ActivityStatusCode.Ok);

            return TypedResults.Ok(forecast);
        }
        catch (Exception ex)
        {
            // Mark the activity as failed with the error, then let it propagate to the caller.
            // The exception is not logged here to avoid logging and rethrowing the same exception
            // (it will be logged by the telemetry pipeline configured in the host).
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);

            throw;
        }
    }
}
