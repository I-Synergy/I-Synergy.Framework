namespace Sample.Api.Aot.Models;

/// <summary>
/// A sample weather forecast for one day.
/// </summary>
public sealed class WeatherForecast
{
    /// <summary>
    /// Gets the day of the forecast.
    /// </summary>
    public DateOnly Date { get; init; }

    /// <summary>
    /// Gets the temperature in degrees Celsius.
    /// </summary>
    public int TemperatureC { get; init; }

    /// <summary>
    /// Gets a short text summary of the weather.
    /// </summary>
    public string? Summary { get; init; }

    /// <summary>
    /// Gets the temperature in degrees Fahrenheit, calculated from <see cref="TemperatureC"/>.
    /// </summary>
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
