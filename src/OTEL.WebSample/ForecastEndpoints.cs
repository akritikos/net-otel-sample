namespace Kritikos.OTEL.WebSample;

using System.Diagnostics;
using System.Text.Json;

using Kritikos.AspNetCore.WeatherSample;

using Microsoft.AspNetCore.Http.HttpResults;

/// <summary>Demonstrates a genuine distributed forecast request.</summary>
public static partial class ForecastEndpoints
{
  /// <summary>Registers versioned forecast routes and preserves the existing demo URLs.</summary>
  /// <param name="endpoints">The route builder.</param>
  public static void MapForecastEndpoints(this IEndpointRouteBuilder endpoints)
  {
    ArgumentNullException.ThrowIfNull(endpoints);
    endpoints.MapGet("/weatherforecast/{city}", GetForecastAsync).WithTags("Weather forecast").AllowAnonymous()
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .ProducesProblem(StatusCodes.Status502BadGateway)
      .ProducesProblem(StatusCodes.Status504GatewayTimeout);
    endpoints.MapGet("/chain", GetChainAsync).WithTags("Weather forecast").AllowAnonymous()
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .ProducesProblem(StatusCodes.Status502BadGateway)
      .ProducesProblem(StatusCodes.Status504GatewayTimeout);
    endpoints.MapGroup("/api/v1/weatherforecasts").WithTags("Weather forecast").AllowAnonymous()
      .MapGet("/{city}", GetForecastAsync)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .ProducesProblem(StatusCodes.Status502BadGateway)
      .ProducesProblem(StatusCodes.Status504GatewayTimeout);
  }

  /// <summary>Loads the forecast from the enrichment service, preserving the existing response fields.</summary>
  private static async Task<Results<Ok<WeatherForecast>, ProblemHttpResult>> GetForecastAsync(
    string city,
    IHttpClientFactory clients,
    ILogger<Program> logger,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(city) || city.Length > 100)
    {
      return TypedResults.Problem(statusCode: 400, title: "City must contain between 1 and 100 characters.");
    }

    using var activity = Telemetry.Source.StartActivity("GetCityWeather");
    var forecast = await LoadForecastAsync(city, clients, cancellationToken);
    ForecastCompleted(logger);
    return TypedResults.Ok(forecast);
  }

  /// <summary>Preserves the original chain response envelope without a localhost self-call.</summary>
  private static async Task<Ok<ChainResponse>> GetChainAsync(
    IHttpClientFactory clients,
    CancellationToken cancellationToken)
  {
    using var activity = Telemetry.Source.StartActivity("ChainRequest");
    var forecast = await LoadForecastAsync("London", clients, cancellationToken);
    return TypedResults.Ok(new ChainResponse(
      true,
      forecast.City,
      JsonSerializer.Serialize(forecast, WeatherJsonContext.Default.WeatherForecast)));
  }

  /// <summary>Loads the downstream response without swallowing transport failures.</summary>
  private static async Task<WeatherForecast> LoadForecastAsync(
    string city,
    IHttpClientFactory clients,
    CancellationToken cancellationToken)
  {
    var activity = Activity.Current;
    using var client = clients.CreateClient("Enrichment");
    try
    {
      return await client.GetFromJsonAsync(
        new Uri($"api/v1/enrichments/?city={Uri.EscapeDataString(city)}", UriKind.Relative),
        WeatherJsonContext.Default.WeatherForecast,
        cancellationToken) ?? throw new InvalidDataException("Enrichment returned no forecast.");
    }
    catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or InvalidDataException or JsonException)
    {
      activity?.SetStatus(ActivityStatusCode.Error, "Distributed forecast failed.");
      activity?.AddException(exception);
      throw;
    }
  }

  /// <summary>Logs completion with the current trace context.</summary>
  [LoggerMessage(Level = LogLevel.Information, Message = "Distributed weather forecast completed")]
  private static partial void ForecastCompleted(ILogger logger);

  /// <summary>The legacy chain response contract.</summary>
  /// <param name="Chain">Whether this is a chained request.</param>
  /// <param name="City">The forecast city.</param>
  /// <param name="Result">The serialized forecast.</param>
  internal sealed record ChainResponse(bool Chain, string City, string Result);
}
