namespace Kritikos.OTEL.WeatherLookup;

using System.Collections.Immutable;
using System.Globalization;

using Kritikos.AspNetCore.WeatherSample;

using Microsoft.Extensions.Options;

/// <summary>Forecasts a city's noon by simulating an ensemble of possible mornings and reporting their consensus.</summary>
/// <param name="options">The ensemble size.</param>
/// <remarks>
/// Each forecast is repeatable: the city alone seeds its climate and the city and date seed the day's weather, so the
/// same request always yields the same forecast. The simulation is deliberately CPU-bound, to give span and CPU profiles
/// the sample's own code to show.
/// </remarks>
internal sealed class ForecastModel(IOptions<ForecastModelOptions> options)
{
  /// <summary>The simulated minutes from midnight to noon.</summary>
  private const int Noon = 12 * 60;

  /// <summary>The share of a temperature anomaly that fades each minute.</summary>
  private const double Reversion = 1.0 / 180;

  /// <summary>The random temperature change per minute, which keeps anomalies near two degrees.</summary>
  private const double Volatility = 0.21;

  /// <summary>How far noon sits above the day's mean temperature, as a share of the daily range.</summary>
  private const double NoonWarming = 0.7;

  /// <summary>How much colder each rougher condition makes noon, in degrees Celsius.</summary>
  private const double ConditionCooling = 1.5;

  /// <summary>Gets the conditions the model reports, from calmest to roughest.</summary>
  internal static ImmutableArray<string> Conditions { get; } = ["Sunny", "Cloudy", "Rainy", "Stormy"];

  /// <summary>Gets how many possible mornings each forecast simulates.</summary>
  internal int EnsembleMembers => options.Value.EnsembleMembers;

  /// <summary>Forecasts noon on the given date for a city.</summary>
  /// <param name="city">The city; letter case and surrounding spaces do not change the forecast.</param>
  /// <param name="date">The forecast date.</param>
  /// <param name="cancellationToken">Stops the simulation between ensemble members.</param>
  /// <returns>The mean noon temperature and the most common noon condition across the ensemble.</returns>
  internal WeatherForecast Forecast(string city, DateOnly date, CancellationToken cancellationToken)
  {
    var name = city.Trim().ToUpperInvariant();
    var weather = SimulationRandom.Create(string.Create(CultureInfo.InvariantCulture, $"{name}|{date:O}"));
    var day = Day.Sample(SimulationRandom.Create(name), weather, date);
    var members = EnsembleMembers;
    var total = 0.0;
    Span<int> votes = stackalloc int[Conditions.Length];
    for (var member = 0; member < members; member++)
    {
      cancellationToken.ThrowIfCancellationRequested();
      var (temperature, condition) = SimulateMorning(day, weather);
      total += temperature;
      votes[condition]++;
    }

    return new WeatherForecast(city, date, (int)Math.Round(total / members), Conditions[Consensus(votes)]);
  }

  /// <summary>Simulates one possible morning minute by minute and reports its noon.</summary>
  /// <param name="day">The day's weather.</param>
  /// <param name="random">The day's random source.</param>
  /// <returns>The noon temperature and the index of the noon condition.</returns>
  /// <remarks>
  /// The temperature anomaly drifts randomly and fades back towards zero, an Ornstein-Uhlenbeck process. Every hour the
  /// condition may move one step calmer or rougher.
  /// </remarks>
  private static (double Temperature, int Condition) SimulateMorning(Day day, SimulationRandom random)
  {
    var anomaly = 0.0;
    var condition = (int)(day.Wetness * (Conditions.Length - 1));
    for (var minute = 1; minute <= Noon; minute++)
    {
      anomaly += (-Reversion * anomaly) + (Volatility * random.NextGaussian());
      if (minute % 60 == 0)
      {
        condition = NextCondition(condition, day.Wetness, random);
      }
    }

    var temperature = day.MeanTemperature + (NoonWarming * day.DailyRange) + anomaly - (ConditionCooling * condition);
    return (Temperature: temperature, Condition: condition);
  }

  /// <summary>Moves the condition one step rougher or calmer, or keeps it.</summary>
  /// <param name="condition">The current condition index.</param>
  /// <param name="wetness">How strongly the weather drifts towards rain, from 0 to 1.</param>
  /// <param name="random">The day's random source.</param>
  /// <returns>The next hour's condition index.</returns>
  /// <remarks>The condition gets rougher with probability <c>wetness / 4</c> and calmer with <c>(1 - wetness) / 4</c>.</remarks>
  private static int NextCondition(int condition, double wetness, SimulationRandom random)
  {
    var draw = random.NextDouble();
    if (draw < wetness / 4)
    {
      return Math.Min(condition + 1, Conditions.Length - 1);
    }

    return draw < 0.25 ? Math.Max(condition - 1, 0) : condition;
  }

  /// <summary>Picks the condition most ensemble members reached, preferring the calmer one on a tie.</summary>
  /// <param name="votes">How many members reached each condition.</param>
  /// <returns>The winning condition index.</returns>
  private static int Consensus(ReadOnlySpan<int> votes)
  {
    var best = 0;
    for (var index = 1; index < votes.Length; index++)
    {
      if (votes[index] > votes[best])
      {
        best = index;
      }
    }

    return best;
  }

  /// <summary>A city's weather on a date, before minute-by-minute variation.</summary>
  /// <param name="MeanTemperature">The day's mean temperature in degrees Celsius.</param>
  /// <param name="DailyRange">How far the day's warmest hour rises above its mean, in degrees Celsius.</param>
  /// <param name="Wetness">How strongly the weather drifts towards rain, from 0 to 1.</param>
  private readonly record struct Day(double MeanTemperature, double DailyRange, double Wetness)
  {
    /// <summary>Draws a day's weather from the city's climate, the season and the day's own variation.</summary>
    /// <param name="climate">The city's random source, which gives the city the same climate on every date.</param>
    /// <param name="weather">The day's random source, which varies the weather from one day to the next.</param>
    /// <param name="date">The forecast date.</param>
    /// <returns>The day's weather, with seasons that peak in late July.</returns>
    internal static Day Sample(SimulationRandom climate, SimulationRandom weather, DateOnly date)
    {
      var season = Math.Cos(2 * Math.PI * (date.DayOfYear - 200) / 365.25);
      return new Day(
        MeanTemperature: 12 + (10 * season) + ((climate.NextDouble() - 0.5) * 16) + (3 * weather.NextGaussian()),
        DailyRange: 2 + (climate.NextDouble() * 5),
        Wetness: Math.Clamp(0.1 + (climate.NextDouble() * 0.6) + ((weather.NextDouble() - 0.5) * 0.3), 0, 1));
    }
  }
}
