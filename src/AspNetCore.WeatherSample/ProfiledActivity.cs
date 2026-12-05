namespace Kritikos.AspNetCore.WeatherSample;

using System.Diagnostics;

/// <summary>Starts spans that Pyroscope span profiles attribute CPU samples to.</summary>
public static class ProfiledActivity
{
  /// <summary>Starts an internal span for CPU-bound work, nested under the current span.</summary>
  /// <param name="source">The component's activity source.</param>
  /// <param name="name">The span name.</param>
  /// <returns>The started span, or <see langword="null"/> when nothing samples it.</returns>
  /// <remarks>
  /// Pyroscope's span processor writes a span's ID into the profiler's context for the current thread only when the span
  /// has no parent <see cref="Activity"/> in this process, and clears it when that span ends. Work that resumes after an
  /// <c>await</c> can run on another thread, whose context then names another span or none. Passing the current span's
  /// context as an explicit parent keeps the new span nested in the trace while its <see cref="Activity.Parent"/> stays
  /// empty, so the processor marks the thread doing the work. Stopping the span restores the enclosing span as current,
  /// but the processor clears the thread's context, so the enclosing span's remaining work belongs to no span profile.
  /// </remarks>
  public static Activity? StartProfiledActivity(this ActivitySource source, string name)
  {
    ArgumentNullException.ThrowIfNull(source);
    return source.StartActivity(name, ActivityKind.Internal, Activity.Current?.Context ?? default);
  }
}
