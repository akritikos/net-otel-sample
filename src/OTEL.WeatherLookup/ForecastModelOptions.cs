namespace Kritikos.OTEL.WeatherLookup;

/// <summary>Sizes the simulated forecast model.</summary>
internal sealed class ForecastModelOptions
{
  /// <summary>The configuration section that binds these options.</summary>
  internal const string Section = "ForecastModel";

  /// <summary>The message reported when <see cref="EnsembleMembers"/> is out of range.</summary>
  internal const string Requirement = "ForecastModel:EnsembleMembers must be between 1 and 100000.";

  /// <summary>Gets or sets how many possible mornings the model simulates per forecast.</summary>
  /// <remarks>Each member simulates one morning minute by minute, so CPU time grows linearly with this value.</remarks>
  public int EnsembleMembers { get; set; } = 3_500;

  /// <summary>Checks that the ensemble has at least one and at most 100,000 members.</summary>
  /// <param name="options">The options to check.</param>
  /// <returns>Whether the options are usable.</returns>
  internal static bool IsValid(ForecastModelOptions options) => options.EnsembleMembers is > 0 and <= 100_000;
}
