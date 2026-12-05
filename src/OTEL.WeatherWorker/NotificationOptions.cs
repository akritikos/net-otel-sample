namespace Kritikos.OTEL.WeatherWorker;

/// <summary>Sizes the simulated notification fan-out.</summary>
internal sealed class NotificationOptions
{
  /// <summary>The configuration section that binds these options.</summary>
  internal const string Section = "Notifications";

  /// <summary>The message reported when <see cref="Subscribers"/> is out of range.</summary>
  internal const string Requirement = "Notifications:Subscribers must be between 1 and 1000000.";

  /// <summary>Gets or sets how many subscribers receive each forecast.</summary>
  /// <remarks>Each subscriber gets a separately serialized message, so CPU time and allocations grow linearly with this value.</remarks>
  public int Subscribers { get; set; } = 100_000;

  /// <summary>Checks that each forecast reaches at least one and at most 1,000,000 subscribers.</summary>
  /// <param name="options">The options to check.</param>
  /// <returns>Whether the options are usable.</returns>
  internal static bool IsValid(NotificationOptions options) => options.Subscribers is > 0 and <= 1_000_000;
}
