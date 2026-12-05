namespace Kritikos.OTEL.WeatherWorker;

using System.Diagnostics;

using Kritikos.AspNetCore.WeatherSample;

using Microsoft.AspNetCore.Http.HttpResults;

/// <summary>Accepts notification jobs without waiting for processing.</summary>
internal static partial class JobEndpoints
{
  /// <summary>Registers the public job submission route.</summary>
  /// <param name="endpoints">The route builder.</param>
  internal static void MapJobEndpoints(this IEndpointRouteBuilder endpoints) =>
    endpoints.MapGroup("/api/v1/jobs").WithTags("Weather jobs").AllowAnonymous()
      .MapPost("/", Enqueue)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

  /// <summary>Captures the producer context and explicitly rejects invalid or excess work.</summary>
  private static Results<Accepted, ProblemHttpResult> Enqueue(
    WeatherForecast forecast,
    ForecastQueue queue,
    ILoggerFactory loggerFactory)
  {
    if (string.IsNullOrWhiteSpace(forecast.City) || forecast.City.Length > 100)
    {
      return TypedResults.Problem(statusCode: 400, title: "City must contain between 1 and 100 characters.");
    }

    using var activity = Telemetry.Source.StartActivity("QueueForecast", ActivityKind.Producer);
    var logger = loggerFactory.CreateLogger("WeatherWorker");
    var parent = Activity.Current?.Context ?? default;
    if (!queue.TryEnqueue(forecast, parent))
    {
      activity?.SetStatus(ActivityStatusCode.Error, "The forecast queue is full.");
      QueueFull(logger);
      return TypedResults.Problem(statusCode: 503, title: "The forecast queue is full. Try again later.");
    }

    JobAccepted(logger);
#pragma warning disable CA2234 // The Uri overload requires a Location; this queue has no status resource.
    return TypedResults.Accepted((string?)null);
#pragma warning restore CA2234
  }

  /// <summary>Logs acceptance while the producer activity is current.</summary>
  [LoggerMessage(Level = LogLevel.Information, Message = "Forecast notification queued")]
  private static partial void JobAccepted(ILogger logger);

  /// <summary>Records a full queue rather than silently dropping work.</summary>
  [LoggerMessage(Level = LogLevel.Warning, Message = "Forecast notification rejected because the queue is full")]
  private static partial void QueueFull(ILogger logger);
}
