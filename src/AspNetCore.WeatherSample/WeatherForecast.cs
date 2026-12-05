namespace Kritikos.AspNetCore.WeatherSample;

/// <summary>Weather data exchanged by the sample services.</summary>
/// <param name="City">The requested city.</param>
/// <param name="Date">The forecast date.</param>
/// <param name="TemperatureC">The temperature in degrees Celsius.</param>
/// <param name="Condition">The simulated weather condition.</param>
/// <param name="Recommendation">Advice supplied by the enrichment service.</param>
public sealed record WeatherForecast(
  string City,
  DateOnly Date,
  int TemperatureC,
  string Condition,
  string? Recommendation = null);
