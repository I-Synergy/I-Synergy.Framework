using Microsoft.AspNetCore.Http.HttpResults;
using Sample.Api.Aot.Models;

namespace Sample.Api.Aot.Endpoints;

/// <summary>
/// Minimal API endpoints that return a sample five-day weather forecast.
/// </summary>
public static class WeatherForecastEndpoints
{
    private static readonly string[] Summaries =
    [
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    ];

    /// <summary>
    /// Maps the endpoint <c>GET /WeatherForecast</c>.
    /// </summary>
    /// <param name="app">The route builder.</param>
    public static void MapWeatherForecastEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/WeatherForecast", GetWeatherForecast)
            .WithTags("WeatherForecast")
            .WithSummary("Get a five-day sample forecast")
            .RequireRateLimiting("api")
            .Produces<WeatherForecast[]>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status429TooManyRequests);
    }

    private static Ok<WeatherForecast[]> GetWeatherForecast()
    {
        var forecast = Enumerable.Range(1, 5)
            .Select(index => new WeatherForecast
            {
                Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                TemperatureC = Random.Shared.Next(-20, 55),
                Summary = Summaries[Random.Shared.Next(Summaries.Length)]
            })
            .ToArray();

        return TypedResults.Ok(forecast);
    }
}
