namespace Kritikos.OTEL.WebSample;

using System.Diagnostics;

/// <summary>Diagnostics for the entry service's forecast operations.</summary>
internal static class Telemetry
{
  /// <summary>The component activity source.</summary>
  internal static readonly ActivitySource Source = new("Kritikos.OTEL.WebSample.Forecast");
}
