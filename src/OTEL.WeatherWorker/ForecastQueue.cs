namespace Kritikos.OTEL.WeatherWorker;

using System.Diagnostics;
using System.Threading.Channels;

using Kritikos.AspNetCore.WeatherSample;

/// <summary>A bounded, process-local queue which carries only data and an explicit parent context.</summary>
internal sealed class ForecastQueue
{
  /// <summary>Pending work, with backpressure rather than silent drops.</summary>
  private readonly Channel<ForecastJob> channel = Channel.CreateBounded<ForecastJob>(
    new BoundedChannelOptions(100) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

  /// <summary>Attempts to accept work without retaining a request or its activity.</summary>
  /// <param name="forecast">The notification data.</param>
  /// <param name="parent">The producer context.</param>
  /// <returns>Whether capacity was available to accept the job.</returns>
  internal bool TryEnqueue(WeatherForecast forecast, ActivityContext parent) =>
    channel.Writer.TryWrite(new ForecastJob(forecast, parent));

  /// <summary>Reads queued work until host cancellation.</summary>
  /// <param name="cancellationToken">Host shutdown cancellation.</param>
  /// <returns>The pending notification jobs.</returns>
  internal IAsyncEnumerable<ForecastJob> ReadAllAsync(CancellationToken cancellationToken) =>
    channel.Reader.ReadAllAsync(cancellationToken);
}
