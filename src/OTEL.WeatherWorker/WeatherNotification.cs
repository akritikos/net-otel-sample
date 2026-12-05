namespace Kritikos.OTEL.WeatherWorker;

/// <summary>The message one subscriber receives about a forecast.</summary>
/// <param name="Subscriber">The subscriber's number.</param>
/// <param name="City">The forecast city.</param>
/// <param name="Date">The forecast date.</param>
/// <param name="Temperature">The temperature in the subscriber's preferred unit.</param>
/// <param name="Condition">The forecast condition.</param>
/// <param name="Recommendation">The enrichment service's advice.</param>
internal sealed record WeatherNotification(
  int Subscriber,
  string City,
  DateOnly Date,
  string Temperature,
  string Condition,
  string? Recommendation);
