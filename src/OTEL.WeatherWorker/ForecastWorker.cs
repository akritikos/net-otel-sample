namespace Kritikos.OTEL.WeatherWorker;

using System.Diagnostics;

/// <summary>Processes queued notifications under their captured trace contexts.</summary>
/// <param name="queue">The process-local queue.</param>
/// <param name="renderer">Renders each forecast for its subscribers.</param>
/// <param name="logger">The correlated notification logger.</param>
internal sealed partial class ForecastWorker(
  ForecastQueue queue,
  NotificationRenderer renderer,
  ILogger<ForecastWorker> logger) : BackgroundService
{
  /// <summary>Continues a job's trace even after its originating request has finished.</summary>
  /// <param name="stoppingToken">Host shutdown cancellation.</param>
  /// <returns>The processing loop's lifetime.</returns>
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    await foreach (var job in queue.ReadAllAsync(stoppingToken))
    {
      using var activity = Telemetry.Source.StartActivity("ProcessForecast", ActivityKind.Consumer, job.Parent);
      activity?.SetTag("kritikos.notification.subscribers", renderer.Subscribers);
      var bytes = renderer.Render(job.Forecast, stoppingToken);
      NotificationProcessed(logger, job.Forecast.TemperatureC, renderer.Subscribers, bytes);
    }
  }

  /// <summary>Logs the rendered notifications with the consumer trace and span identifiers.</summary>
  [LoggerMessage(
    Level = LogLevel.Information,
    Message = "Rendered forecast notification with temperature {TemperatureC} C for {Subscribers} subscribers in {Bytes} bytes")]
  private static partial void NotificationProcessed(ILogger logger, int temperatureC, int subscribers, long bytes);
}
