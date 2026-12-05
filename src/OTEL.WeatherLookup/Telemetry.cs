namespace Kritikos.OTEL.WeatherLookup;

using System.Diagnostics;

/// <summary>Diagnostics for lookup operations.</summary>
internal static class Telemetry
{
  /// <summary>The component activity source.</summary>
  internal static readonly ActivitySource Source = new("Kritikos.OTEL.WeatherLookup.Lookup");
}
