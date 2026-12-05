namespace Kritikos.OTEL.WeatherWorker;

using System.Diagnostics;

/// <summary>Diagnostics spanning the queue producer and consumer.</summary>
internal static class Telemetry
{
  /// <summary>The component activity source.</summary>
  internal static readonly ActivitySource Source = new("Kritikos.OTEL.WeatherWorker.Notifications");
}
