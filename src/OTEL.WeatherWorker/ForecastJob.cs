namespace Kritikos.OTEL.WeatherWorker;

using System.Diagnostics;

using Kritikos.AspNetCore.WeatherSample;

/// <summary>The immutable hand-off between the HTTP request and the background consumer.</summary>
/// <param name="Forecast">The notification data.</param>
/// <param name="Parent">The producer span context, independent of request lifetime.</param>
internal sealed record ForecastJob(WeatherForecast Forecast, ActivityContext Parent);
