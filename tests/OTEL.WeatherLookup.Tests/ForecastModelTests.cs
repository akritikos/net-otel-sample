namespace Kritikos.OTEL.WeatherLookup.Tests;

using Kritikos.OTEL.WeatherLookup;

using Microsoft.Extensions.Options;

public class ForecastModelTests
{
  private static readonly DateOnly Winter = new(2026, 1, 15);

  private static readonly DateOnly Summer = new(2026, 7, 15);

  [Test]
  public async Task Forecast_SameCityInAnotherCase_ReturnsSameForecast()
  {
    var forecast = CreateModel().Forecast("London", Summer, CancellationToken.None);

    var repeated = CreateModel().Forecast("  LONDON ", Summer, CancellationToken.None);

    await Assert.That(repeated.TemperatureC).IsEqualTo(forecast.TemperatureC);
    await Assert.That(repeated.Condition).IsEqualTo(forecast.Condition);
  }

  [Test]
  [Arguments("London")]
  [Arguments("Athens")]
  [Arguments("Oslo")]
  public async Task Forecast_WinterAndSummer_SummerIsWarmer(string city)
  {
    var model = CreateModel();

    var winter = model.Forecast(city, Winter, CancellationToken.None);
    var summer = model.Forecast(city, Summer, CancellationToken.None);

    await Assert.That(summer.TemperatureC).IsGreaterThan(winter.TemperatureC);
  }

  [Test]
  public async Task Forecast_ManyCities_VariesTemperatureAndCondition()
  {
    var model = CreateModel();
    string[] cities = ["London", "Athens", "Oslo", "Madrid", "Berlin", "Rome", "Dublin", "Vienna", "Lisbon", "Warsaw"];

    var forecasts = cities.Select(city => model.Forecast(city, Summer, CancellationToken.None)).ToArray();

    await Assert.That(forecasts.Select(forecast => forecast.TemperatureC).Distinct().Count()).IsGreaterThan(1);
    await Assert.That(forecasts.Select(forecast => forecast.Condition).Distinct().Count()).IsGreaterThan(1);
    await Assert.That(forecasts.All(forecast => ForecastModel.Conditions.Contains(forecast.Condition))).IsTrue();
  }

  [Test]
  public void Forecast_CancelledToken_ThrowsOperationCanceledException()
  {
    var model = CreateModel();

    Assert.ThrowsExactly<OperationCanceledException>(
      () => model.Forecast("London", Summer, new CancellationToken(canceled: true)));
  }

  private static ForecastModel CreateModel() =>
    new(Options.Create(new ForecastModelOptions { EnsembleMembers = 200 }));
}
