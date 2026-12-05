namespace Kritikos.OTEL.WeatherEnrichment;

using System.Collections.Immutable;
using System.Globalization;

using Kritikos.AspNetCore.WeatherSample;

using Microsoft.Extensions.Options;

/// <summary>Advises on a forecast by simulating many possible days around it.</summary>
/// <param name="options">The number of simulated days.</param>
/// <remarks>
/// Each piece of advice is repeatable: the forecast seeds every random draw, so the same forecast always yields the same
/// advice. The simulation is deliberately CPU-bound, to give span and CPU profiles the sample's own code to show.
/// </remarks>
internal sealed class AdviceModel(IOptions<AdviceModelOptions> options)
{
  /// <summary>The advice for days that are mostly cold.</summary>
  internal const string WarmCoat = "Wear a warm coat.";

  /// <summary>The advice for days that are mostly wet.</summary>
  internal const string Umbrella = "Take an umbrella.";

  /// <summary>The advice for days that are mostly hot.</summary>
  internal const string Shade = "Stay in the shade.";

  /// <summary>The advice when no risk dominates the day.</summary>
  internal const string Outdoors = "Enjoy the outdoors.";

  /// <summary>The first simulated hour of each day.</summary>
  private const int FirstHour = 8;

  /// <summary>The last simulated hour of each day.</summary>
  private const int LastHour = 20;

  /// <summary>Feels-like temperatures below this many degrees Celsius count as cold.</summary>
  private const double Cold = 8;

  /// <summary>Feels-like temperatures above this many degrees Celsius count as hot.</summary>
  private const double Hot = 27;

  /// <summary>How far the feels-like temperature strays from the hour's expected value, in degrees Celsius.</summary>
  private const double FeelsLikeSpread = 2;

  /// <summary>The share of simulated hours a risk must affect before the model warns about it.</summary>
  private const double Threshold = 0.4;

  /// <summary>The index of cold hours in the risk counts.</summary>
  private const int ColdRisk = 0;

  /// <summary>The index of wet hours in the risk counts.</summary>
  private const int WetRisk = 1;

  /// <summary>The index of hot hours in the risk counts.</summary>
  private const int HotRisk = 2;

  /// <summary>Gets how many possible days each forecast simulates.</summary>
  internal int Scenarios => options.Value.Scenarios;

  /// <summary>Gets the advice for each risk, in the order that breaks ties.</summary>
  private static ImmutableArray<string> Warnings { get; } = [WarmCoat, Umbrella, Shade];

  /// <summary>Advises on a forecast.</summary>
  /// <param name="forecast">The forecast; letter case and surrounding spaces in its city do not change the advice.</param>
  /// <param name="cancellationToken">Stops the simulation between days.</param>
  /// <returns>
  /// A warning about the risk that affects the most simulated hours, if it affects at least 40% of them; otherwise
  /// <see cref="Outdoors"/>.
  /// </returns>
  internal string Advise(WeatherForecast forecast, CancellationToken cancellationToken)
  {
    var random = SimulationRandom.Create(string.Create(
      CultureInfo.InvariantCulture,
      $"{forecast.City?.Trim().ToUpperInvariant()}|{forecast.Date:O}|{forecast.TemperatureC}|{forecast.Condition}"));
    var rainChance = RainChance(forecast.Condition);
    var scenarios = Scenarios;
    Span<int> risks = stackalloc int[Warnings.Length];
    for (var scenario = 0; scenario < scenarios; scenario++)
    {
      cancellationToken.ThrowIfCancellationRequested();
      SimulateDay(forecast.TemperatureC, rainChance, random, risks);
    }

    return Choose(risks, scenarios * (LastHour - FirstHour + 1));
  }

  /// <summary>Simulates one possible day hour by hour and counts the hours each risk affects.</summary>
  /// <param name="temperature">The forecast noon temperature in degrees Celsius.</param>
  /// <param name="rainChance">The chance that it rains in any hour.</param>
  /// <param name="random">The forecast's random source.</param>
  /// <param name="risks">The hours affected by each risk so far.</param>
  private static void SimulateDay(int temperature, double rainChance, SimulationRandom random, Span<int> risks)
  {
    for (var hour = FirstHour; hour <= LastHour; hour++)
    {
      var feelsLike = temperature + DailyOffset(hour) + (FeelsLikeSpread * random.NextGaussian());
      if (feelsLike < Cold)
      {
        risks[ColdRisk]++;
      }
      else if (feelsLike > Hot)
      {
        risks[HotRisk]++;
      }

      if (random.NextDouble() < rainChance)
      {
        risks[WetRisk]++;
      }
    }
  }

  /// <summary>Gets how far an hour's expected temperature sits from noon's.</summary>
  /// <param name="hour">The hour of the day.</param>
  /// <returns>The offset in degrees Celsius: 3 colder at 08:00, close to noon's at 12:00 and 1 warmer at 15:00.</returns>
  private static double DailyOffset(int hour) => (4 * Math.Sin(Math.PI * (hour - FirstHour) / 14)) - 3;

  /// <summary>Gets the chance that it rains in any hour of a day with the given condition.</summary>
  /// <param name="condition">The forecast condition.</param>
  /// <returns>The hourly chance of rain; conditions the lookup service does not report count as cloudy.</returns>
  private static double RainChance(string? condition) => condition switch
  {
    "Sunny" => 0.02,
    "Rainy" => 0.6,
    "Stormy" => 0.85,
    _ => 0.1,
  };

  /// <summary>Picks the warning for the risk that affected the most hours, if it affected enough of them.</summary>
  /// <param name="risks">The hours affected by each risk.</param>
  /// <param name="hours">The number of simulated hours.</param>
  /// <returns>The warning, or <see cref="Outdoors"/>.</returns>
  private static string Choose(ReadOnlySpan<int> risks, int hours)
  {
    var worst = 0;
    for (var risk = 1; risk < risks.Length; risk++)
    {
      if (risks[risk] > risks[worst])
      {
        worst = risk;
      }
    }

    return risks[worst] >= Threshold * hours ? Warnings[worst] : Outdoors;
  }
}
