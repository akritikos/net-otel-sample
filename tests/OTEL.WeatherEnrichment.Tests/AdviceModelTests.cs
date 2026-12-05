namespace Kritikos.OTEL.WeatherEnrichment.Tests;

using Kritikos.AspNetCore.WeatherSample;
using Kritikos.OTEL.WeatherEnrichment;

using Microsoft.Extensions.Options;

public class AdviceModelTests
{
  private static readonly DateOnly Date = new(2026, 12, 3);

  [Test]
  [Arguments(0, "Cloudy", AdviceModel.WarmCoat)]
  [Arguments(20, "Cloudy", AdviceModel.Outdoors)]
  [Arguments(35, "Sunny", AdviceModel.Shade)]
  [Arguments(20, "Rainy", AdviceModel.Umbrella)]
  public async Task Advise_Forecast_WarnsAboutDominantRisk(int temperature, string condition, string advice)
  {
    var model = CreateModel();

    var result = model.Advise(new WeatherForecast("London", Date, temperature, condition), CancellationToken.None);

    await Assert.That(result).IsEqualTo(advice);
  }

  [Test]
  public async Task Advise_UnknownCondition_CountsAsCloudy()
  {
    var model = CreateModel();

    var result = model.Advise(new WeatherForecast("London", Date, 20, "Foggy"), CancellationToken.None);

    await Assert.That(result).IsEqualTo(AdviceModel.Outdoors);
  }

  [Test]
  public void Advise_CancelledToken_ThrowsOperationCanceledException()
  {
    var model = CreateModel();

    Assert.ThrowsExactly<OperationCanceledException>(() => model.Advise(
      new WeatherForecast("London", Date, 20, "Cloudy"),
      new CancellationToken(canceled: true)));
  }

  private static AdviceModel CreateModel() => new(Options.Create(new AdviceModelOptions { Scenarios = 2_000 }));
}
