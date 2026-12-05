namespace Kritikos.OTEL.WeatherLookup;

using Kritikos.AspNetCore.WeatherSample;

using Microsoft.AspNetCore.Http.HttpResults;

/// <summary>Produces simulated observations with correlated diagnostic logs.</summary>
internal static partial class LookupEndpoints
{
  /// <summary>Registers the public lookup route.</summary>
  /// <param name="endpoints">The route builder.</param>
  internal static void MapLookupEndpoints(this IEndpointRouteBuilder endpoints) =>
    endpoints.MapGroup("/api/v1/lookups").WithTags("Weather lookup").AllowAnonymous()
      .MapGet("/", LookupAsync)
      .ProducesProblem(StatusCodes.Status400BadRequest);

  /// <summary>Simulates fetching a weather observation.</summary>
  private static async Task<Results<Ok<WeatherForecast>, ProblemHttpResult>> LookupAsync(
    string city,
    ILoggerFactory loggerFactory,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(city) || city.Length > 100)
    {
      return TypedResults.Problem(statusCode: 400, title: "City must contain between 1 and 100 characters.");
    }

    using var activity = Telemetry.Source.StartActivity("LookupWeather");
    var logger = loggerFactory.CreateLogger("WeatherLookup");
    await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
    var forecast = new WeatherForecast(city, DateOnly.FromDateTime(DateTime.UtcNow), 18, "Cloudy");
    LookupCompleted(logger);
    return TypedResults.Ok(forecast);
  }

  /// <summary>Logs completion without recording the user-supplied city.</summary>
  [LoggerMessage(Level = LogLevel.Information, Message = "Weather lookup completed")]
  private static partial void LookupCompleted(ILogger logger);
}
