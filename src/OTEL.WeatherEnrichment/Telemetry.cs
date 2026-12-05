namespace Kritikos.OTEL.WeatherEnrichment;

using System.Diagnostics;

/// <summary>Diagnostics for enrichment operations.</summary>
internal static class Telemetry
{
  /// <summary>The component activity source.</summary>
  internal static readonly ActivitySource Source = new("Kritikos.OTEL.WeatherEnrichment.Enrichment");
}
