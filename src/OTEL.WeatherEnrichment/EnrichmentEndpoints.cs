namespace Kritikos.OTEL.WeatherEnrichment;

using System.Diagnostics;

using Kritikos.AspNetCore.WeatherSample;

using Microsoft.AspNetCore.Http.HttpResults;

/// <summary>Adds weather advice and submits asynchronous notification work.</summary>
internal static partial class EnrichmentEndpoints
{
  /// <summary>Registers the public enrichment route.</summary>
  /// <param name="endpoints">The route builder.</param>
  internal static void MapEnrichmentEndpoints(this IEndpointRouteBuilder endpoints) =>
    endpoints.MapGroup("/api/v1/enrichments").WithTags("Weather enrichment").AllowAnonymous()
      .MapGet("/", EnrichAsync)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .ProducesProblem(StatusCodes.Status502BadGateway)
      .ProducesProblem(StatusCodes.Status504GatewayTimeout);

  /// <summary>Gets an observation, adds advice and requires acceptance of its notification job.</summary>
  private static async Task<Results<Ok<WeatherForecast>, ProblemHttpResult>> EnrichAsync(
    string city,
    IHttpClientFactory clients,
    AdviceModel advice,
    ILoggerFactory loggerFactory,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(city) || city.Length > 100)
    {
      return TypedResults.Problem(statusCode: 400, title: "City must contain between 1 and 100 characters.");
    }

    using var activity = Telemetry.Source.StartActivity("EnrichForecast");
    var logger = loggerFactory.CreateLogger("WeatherEnrichment");
    try
    {
      using var lookup = clients.CreateClient("Lookup");
      var forecast = await lookup.GetFromJsonAsync(
        new Uri($"api/v1/lookups/?city={Uri.EscapeDataString(city)}", UriKind.Relative),
        WeatherJsonContext.Default.WeatherForecast,
        cancellationToken) ?? throw new InvalidDataException("Lookup returned no forecast.");
      var enriched = forecast with { Recommendation = ScoreAdvice(advice, forecast, cancellationToken) };

      using var worker = clients.CreateClient("Worker");
      using var response = await worker.PostAsJsonAsync(
        "api/v1/jobs/",
        enriched,
        WeatherJsonContext.Default.WeatherForecast,
        cancellationToken);
      response.EnsureSuccessStatusCode();
      EnrichmentCompleted(logger);
      return TypedResults.Ok(enriched);
    }
    catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or InvalidDataException or System.Text.Json.JsonException)
    {
      activity?.SetStatus(ActivityStatusCode.Error, "Forecast enrichment failed.");
      activity?.AddException(exception);
      throw;
    }
  }

  /// <summary>Runs the advice model in a span of its own, so that span's profile shows only the model.</summary>
  private static string ScoreAdvice(AdviceModel advice, WeatherForecast forecast, CancellationToken cancellationToken)
  {
    using var activity = Telemetry.Source.StartProfiledActivity("ScoreAdvice");
    activity?.SetTag("kritikos.advice.scenarios", advice.Scenarios);
    return advice.Advise(forecast, cancellationToken);
  }

  /// <summary>Logs the enriched forecast in the current request trace.</summary>
  [LoggerMessage(Level = LogLevel.Information, Message = "Forecast enriched and notification accepted")]
  private static partial void EnrichmentCompleted(ILogger logger);
}
