namespace Kritikos.OTEL.WeatherLookup;

using Kritikos.AspNetCore.WeatherSample;

using Microsoft.AspNetCore.Http.HttpResults;

/// <summary>Produces simulated forecasts with correlated diagnostic logs.</summary>
internal static partial class LookupEndpoints
{
  /// <summary>Registers the public lookup route.</summary>
  /// <param name="endpoints">The route builder.</param>
  internal static void MapLookupEndpoints(this IEndpointRouteBuilder endpoints) =>
    endpoints.MapGroup("/api/v1/lookups").WithTags("Weather lookup").AllowAnonymous()
      .MapGet("/", Lookup)
      .ProducesProblem(StatusCodes.Status400BadRequest);

  /// <summary>Forecasts today's noon weather for a city.</summary>
  private static Results<Ok<WeatherForecast>, ProblemHttpResult> Lookup(
    string city,
    ForecastModel model,
    ILoggerFactory loggerFactory,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(city) || city.Length > 100)
    {
      return TypedResults.Problem(statusCode: 400, title: "City must contain between 1 and 100 characters.");
    }

    using var activity = Telemetry.Source.StartActivity("LookupWeather");
    var logger = loggerFactory.CreateLogger("WeatherLookup");
    var forecast = ComputeForecast(model, city, DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);
    LookupCompleted(logger);
    return TypedResults.Ok(forecast);
  }

  /// <summary>Runs the forecast model in a span of its own, so that span's profile shows only the model.</summary>
  private static WeatherForecast ComputeForecast(
    ForecastModel model,
    string city,
    DateOnly date,
    CancellationToken cancellationToken)
  {
    using var activity = Telemetry.Source.StartProfiledActivity("ComputeForecast");
    activity?.SetTag("kritikos.forecast.ensemble_members", model.EnsembleMembers);
    return model.Forecast(city, date, cancellationToken);
  }

  /// <summary>Logs completion without recording the user-supplied city.</summary>
  [LoggerMessage(Level = LogLevel.Information, Message = "Weather lookup completed")]
  private static partial void LookupCompleted(ILogger logger);
}
