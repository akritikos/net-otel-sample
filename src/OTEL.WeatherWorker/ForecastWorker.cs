namespace Kritikos.OTEL.WeatherWorker;

using System.Diagnostics;

/// <summary>Processes queued notifications under their captured trace contexts.</summary>
/// <param name="queue">The process-local queue.</param>
/// <param name="logger">The correlated notification logger.</param>
internal sealed partial class ForecastWorker(
  ForecastQueue queue,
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
      await Task.Delay(TimeSpan.FromMilliseconds(25), stoppingToken);
      NotificationProcessed(logger, job.Forecast.TemperatureC);
    }
  }

  /// <summary>Emits a simulated notification log carrying the consumer trace and span identifiers.</summary>
  [LoggerMessage(Level = LogLevel.Information, Message = "Processed forecast notification with temperature {TemperatureC} C")]
  private static partial void NotificationProcessed(ILogger logger, int temperatureC);
}
