namespace Kritikos.OTEL.WeatherWorker;

using System.Globalization;
using System.Text.Json;

using Kritikos.AspNetCore.WeatherSample;

using Microsoft.Extensions.Options;

/// <summary>Renders a forecast notification for every subscriber.</summary>
/// <param name="options">The number of subscribers.</param>
/// <remarks>
/// Each subscriber gets a separately serialized message, so rendering allocates in proportion to the subscriber count and
/// gives CPU and allocation profiles the sample's own code to show. Odd-numbered subscribers read temperatures in degrees
/// Fahrenheit.
/// </remarks>
internal sealed class NotificationRenderer(IOptions<NotificationOptions> options)
{
  /// <summary>Gets how many subscribers receive each forecast.</summary>
  internal int Subscribers => options.Value.Subscribers;

  /// <summary>Renders a forecast for every subscriber.</summary>
  /// <param name="forecast">The enriched forecast.</param>
  /// <param name="cancellationToken">Stops rendering between subscribers.</param>
  /// <returns>The total size of the rendered messages in bytes.</returns>
  internal long Render(WeatherForecast forecast, CancellationToken cancellationToken)
  {
    var subscribers = Subscribers;
    var bytes = 0L;
    for (var subscriber = 0; subscriber < subscribers; subscriber++)
    {
      cancellationToken.ThrowIfCancellationRequested();
      var notification = new WeatherNotification(
        subscriber,
        forecast.City,
        forecast.Date,
        FormatTemperature(forecast.TemperatureC, fahrenheit: subscriber % 2 == 1),
        forecast.Condition,
        forecast.Recommendation);
      bytes += JsonSerializer.SerializeToUtf8Bytes(notification, NotificationJsonContext.Default.WeatherNotification).Length;
    }

    return bytes;
  }

  /// <summary>Formats a temperature for a subscriber.</summary>
  /// <param name="celsius">The temperature in degrees Celsius.</param>
  /// <param name="fahrenheit">Whether the subscriber reads degrees Fahrenheit.</param>
  /// <returns>The temperature with its unit, rounded to a whole degree.</returns>
  /// <remarks>Rounding to an integer first keeps temperatures just below zero from rendering as <c>-0</c>.</remarks>
  private static string FormatTemperature(int celsius, bool fahrenheit) => fahrenheit
    ? string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round((celsius * 1.8) + 32)} °F")
    : string.Create(CultureInfo.InvariantCulture, $"{celsius} °C");
}
