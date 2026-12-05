namespace Kritikos.OTEL.WeatherEnrichment;

/// <summary>Sizes the simulated advice model.</summary>
internal sealed class AdviceModelOptions
{
  /// <summary>The configuration section that binds these options.</summary>
  internal const string Section = "AdviceModel";

  /// <summary>The message reported when <see cref="Scenarios"/> is out of range.</summary>
  internal const string Requirement = "AdviceModel:Scenarios must be between 1 and 1000000.";

  /// <summary>Gets or sets how many possible days the model simulates per forecast.</summary>
  /// <remarks>Each scenario simulates one day hour by hour, so CPU time grows linearly with this value.</remarks>
  public int Scenarios { get; set; } = 55_000;

  /// <summary>Checks that the model simulates at least one and at most 1,000,000 days.</summary>
  /// <param name="options">The options to check.</param>
  /// <returns>Whether the options are usable.</returns>
  internal static bool IsValid(AdviceModelOptions options) => options.Scenarios is > 0 and <= 1_000_000;
}
