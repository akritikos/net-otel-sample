namespace Kritikos.OTEL.WeatherEnrichment.Tests;

using System.Net;
using System.Net.Http.Json;

using Kritikos.AspNetCore.WeatherSample;
using Kritikos.OTEL.TestSupport;
using Kritikos.OTEL.WeatherEnrichment;

using Microsoft.Extensions.DependencyInjection;

public class EnrichmentEndpointsTests
{
  [Test]
  [Arguments(5, "Wear a warm coat.")]
  [Arguments(10, "Enjoy the outdoors.")]
  public async Task EnrichAsync_Observation_AddsAdviceAndSubmitsOneJob(int temperature, string advice)
  {
    using var handler = new ForecastHandler(temperature);
    await using var host = await WeatherTestHost.StartAsync(
      EnrichmentHost.Build(WeatherTestHost.Arguments, builder =>
      {
        WeatherTestHost.Configure(builder);
        builder.Services.AddHttpClient("Lookup").ConfigurePrimaryHttpMessageHandler(() => handler);
        builder.Services.AddHttpClient("Worker").ConfigurePrimaryHttpMessageHandler(() => handler);
      }));
    using var client = host.CreateClient();

    var forecast = await client.GetFromJsonAsync(
      "api/v1/enrichments/?city=London",
      WeatherJsonContext.Default.WeatherForecast);

    await Assert.That(forecast?.Recommendation).IsEqualTo(advice);
    await Assert.That(handler.Submissions).IsEqualTo(1);
    await Assert.That(handler.SubmittedForecast?.Recommendation).IsEqualTo(advice);
  }

  [Test]
  [Arguments(false)]
  [Arguments(true)]
  public async Task EnrichAsync_DownstreamFailure_ReturnsBadGatewayWithoutRetry(bool workerFails)
  {
    using var handler = new ForecastHandler(18) { WorkerFails = workerFails, LookupFails = !workerFails };
    await using var host = await WeatherTestHost.StartAsync(
      EnrichmentHost.Build(WeatherTestHost.Arguments, builder =>
      {
        WeatherTestHost.Configure(builder);
        builder.Services.AddHttpClient("Lookup").ConfigurePrimaryHttpMessageHandler(() => handler);
        builder.Services.AddHttpClient("Worker").ConfigurePrimaryHttpMessageHandler(() => handler);
      }));
    using var client = host.CreateClient();

    using var response = await client.GetAsync(new Uri("api/v1/enrichments/?city=London", UriKind.Relative));

    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadGateway);
    await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("application/problem+json");
    await Assert.That(handler.Lookups).IsEqualTo(1);
    await Assert.That(handler.Submissions).IsEqualTo(workerFails ? 1 : 0);
  }

  [Test]
  [Arguments("timeout", HttpStatusCode.GatewayTimeout)]
  [Arguments("invalid-json", HttpStatusCode.InternalServerError)]
  [Arguments("null-json", HttpStatusCode.InternalServerError)]
  public async Task EnrichAsync_InvalidDownstreamResponse_ReturnsProblemWithoutSubmittingJob(
    string failure,
    HttpStatusCode expectedStatus)
  {
    using var handler = new ForecastHandler(18) { Failure = failure };
    await using var host = await WeatherTestHost.StartAsync(
      EnrichmentHost.Build(WeatherTestHost.Arguments, builder =>
      {
        WeatherTestHost.Configure(builder);
        builder.Services.AddHttpClient("Lookup").ConfigurePrimaryHttpMessageHandler(() => handler);
      }));
    using var client = host.CreateClient();

    using var response = await client.GetAsync(new Uri("api/v1/enrichments/?city=London", UriKind.Relative));

    await Assert.That(response.StatusCode).IsEqualTo(expectedStatus);
    await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("application/problem+json");
    await Assert.That(handler.Submissions).IsEqualTo(0);
  }

  [Test]
  public async Task EnrichAsync_InvalidCity_RejectsBeforeDownstreamCall()
  {
    using var handler = new ForecastHandler(18);
    await using var host = await WeatherTestHost.StartAsync(
      EnrichmentHost.Build(WeatherTestHost.Arguments, builder =>
      {
        WeatherTestHost.Configure(builder);
        builder.Services.AddHttpClient("Lookup").ConfigurePrimaryHttpMessageHandler(() => handler);
      }));
    using var client = host.CreateClient();

    using var response = await client.GetAsync(new Uri("api/v1/enrichments/?city=%20", UriKind.Relative));

    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    await Assert.That(handler.Lookups).IsEqualTo(0);
  }

  private sealed class ForecastHandler(int temperature) : HttpMessageHandler
  {
    internal bool LookupFails { get; init; }

    internal bool WorkerFails { get; init; }

    internal string? Failure { get; init; }

    internal int Lookups { get; private set; }

    internal int Submissions { get; private set; }

    internal WeatherForecast? SubmittedForecast { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      if (request.Method == HttpMethod.Get)
      {
        Lookups++;
        if (Failure == "timeout")
        {
          throw new TaskCanceledException("Simulated downstream timeout.");
        }

        if (Failure is "invalid-json" or "null-json")
        {
          return new HttpResponseMessage(HttpStatusCode.OK)
          {
            Content = new StringContent(Failure == "null-json" ? "null" : "{invalid"),
          };
        }

        return new HttpResponseMessage(LookupFails ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK)
        {
          Content = JsonContent.Create(
            new WeatherForecast("London", new DateOnly(2026, 12, 3), temperature, "Cloudy"),
            WeatherJsonContext.Default.WeatherForecast),
        };
      }

      Submissions++;
      if (request.Content is { } content)
      {
        SubmittedForecast = await content.ReadFromJsonAsync(
          WeatherJsonContext.Default.WeatherForecast, cancellationToken);
      }

      return new HttpResponseMessage(WorkerFails ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Accepted);
    }
  }
}
