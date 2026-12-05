namespace Kritikos.OTEL.WeatherLookup.Tests;

using System.Net;
using System.Net.Http.Json;

using Kritikos.AspNetCore.WeatherSample;
using Kritikos.OTEL.TestSupport;
using Kritikos.OTEL.WeatherLookup;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

public class LookupEndpointsTests
{
  [Test]
  public async Task Lookup_ValidCity_ReturnsModelForecast()
  {
    await using var host = await WeatherTestHost.StartAsync(
      LookupHost.Build(WeatherTestHost.Arguments, WeatherTestHost.Configure));
    using var client = host.CreateClient();

    var forecast = await client.GetFromJsonAsync(
      "api/v1/lookups/?city=New%20York",
      WeatherJsonContext.Default.WeatherForecast);

    var expected = host.Application.Services.GetRequiredService<ForecastModel>()
      .Forecast("New York", forecast?.Date ?? default, CancellationToken.None);
    await Assert.That(forecast?.City).IsEqualTo("New York");
    await Assert.That(forecast?.TemperatureC).IsEqualTo(expected.TemperatureC);
    await Assert.That(forecast?.Condition).IsEqualTo(expected.Condition);
  }

  [Test]
  [Arguments("")]
  [Arguments("%20")]
  [Arguments("missing")]
  [Arguments("too-long")]
  public async Task Lookup_InvalidCity_ReturnsProblemDetails(string input)
  {
    await using var host = await WeatherTestHost.StartAsync(
      LookupHost.Build(WeatherTestHost.Arguments, WeatherTestHost.Configure));
    using var client = host.CreateClient();
    var query = input == "missing" ? string.Empty : $"?city={(input == "too-long" ? new string('a', 101) : input)}";

    using var response = await client.GetAsync(new Uri($"api/v1/lookups/{query}", UriKind.Relative));

    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("application/problem+json");
  }

  [Test]
  public async Task Lookup_MaximumCityLength_ReturnsObservation()
  {
    await using var host = await WeatherTestHost.StartAsync(
      LookupHost.Build(WeatherTestHost.Arguments, WeatherTestHost.Configure));
    using var client = host.CreateClient();
    var city = new string('a', 100);

    var forecast = await client.GetFromJsonAsync(
      $"api/v1/lookups/?city={city}",
      WeatherJsonContext.Default.WeatherForecast);

    await Assert.That(forecast?.City).IsEqualTo(city);
  }

  [Test]
  [Arguments(0)]
  [Arguments(100_001)]
  public async Task StartAsync_EnsembleMembersOutOfRange_ThrowsOptionsValidationException(int members)
  {
    string[] arguments = [.. WeatherTestHost.Arguments, $"--ForecastModel:EnsembleMembers={members}"];

    await Assert.ThrowsAsync<OptionsValidationException>(async () =>
    {
      await using var host = await WeatherTestHost.StartAsync(LookupHost.Build(arguments, WeatherTestHost.Configure));
    });
  }
}
