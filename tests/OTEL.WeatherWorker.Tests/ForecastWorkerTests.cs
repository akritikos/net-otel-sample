namespace Kritikos.OTEL.WeatherWorker.Tests;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;

using Kritikos.AspNetCore.WeatherSample;
using Kritikos.OTEL.TestSupport;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

public class ForecastWorkerTests
{
  [Test]
  public async Task ExecuteAsync_CompletedProducer_RestoresParentAndTrace()
  {
    var stopped = new ConcurrentBag<Activity>();
    var processed = new TaskCompletionSource<Activity>(TaskCreationOptions.RunContinuationsAsynchronously);
    using var parent = new Activity("test");
    parent.Start();
    var sourceName = Telemetry.Source.Name;
    using var listener = new ActivityListener
    {
      ShouldListenTo = source => source.Name == sourceName,
      Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
      ActivityStopped = activity =>
      {
        if (activity.TraceId == parent.TraceId)
        {
          stopped.Add(activity);
          if (activity.OperationName == "ProcessForecast")
          {
            processed.TrySetResult(activity);
          }
        }
      },
    };
    ActivitySource.AddActivityListener(listener);
    var queue = new ForecastQueue();
    using var producer = Telemetry.Source.StartActivity("QueueForecast", ActivityKind.Producer)
      ?? throw new InvalidOperationException("The test listener did not enable the producer.");
    var producerContext = producer.Context;
    queue.TryEnqueue(new WeatherForecast("London", new DateOnly(2026, 12, 3), 18, "Cloudy"), producerContext);
    producer.Dispose();

    using var worker = new ForecastWorker(
      queue,
      new NotificationRenderer(Options.Create(new NotificationOptions { Subscribers = 10 })),
      NullLogger<ForecastWorker>.Instance);
    await worker.StartAsync(CancellationToken.None);
    try
    {
      var consumer = await processed.Task.WaitAsync(TimeSpan.FromSeconds(10));

      await Assert.That(consumer.TraceId).IsEqualTo(producerContext.TraceId);
      await Assert.That(consumer.ParentSpanId).IsEqualTo(producerContext.SpanId);
      await Assert.That(consumer.Kind).IsEqualTo(ActivityKind.Consumer);
      await Assert.That(consumer.GetTagItem("kritikos.notification.subscribers")).IsEqualTo(10);
      await Assert.That(stopped.Count).IsEqualTo(2);
    }
    finally
    {
      await worker.StopAsync(CancellationToken.None);
    }
  }

  [Test]
  [Arguments(0)]
  [Arguments(1_000_001)]
  public async Task StartAsync_SubscribersOutOfRange_ThrowsOptionsValidationException(int subscribers)
  {
    string[] arguments = [.. WeatherTestHost.Arguments, $"--Notifications:Subscribers={subscribers}"];

    await Assert.ThrowsAsync<OptionsValidationException>(async () =>
    {
      await using var host = await WeatherTestHost.StartAsync(WorkerHost.Build(arguments, WeatherTestHost.Configure));
    });
  }

  [Test]
  public async Task Enqueue_FullQueue_ReturnsServiceUnavailable()
  {
    await using var host = await WeatherTestHost.StartAsync(WorkerHost.Build(WeatherTestHost.Arguments, builder =>
    {
      WeatherTestHost.Configure(builder);
      var registration = builder.Services.Single(service => service.ServiceType == typeof(IHostedService)
        && service.ImplementationType == typeof(ForecastWorker));
      builder.Services.Remove(registration);
    }));
    using var client = host.CreateClient();
    var queue = host.Application.Services.GetRequiredService<ForecastQueue>();
    var forecast = new WeatherForecast("London", new DateOnly(2026, 12, 3), 18, "Cloudy");
    while (queue.TryEnqueue(forecast, default))
    {
    }

    using var response = await client.PostAsJsonAsync(
      "api/v1/jobs/", forecast, WeatherJsonContext.Default.WeatherForecast);

    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
    await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("application/problem+json");
  }

  [Test]
  public async Task Enqueue_InvalidForecast_ReturnsBadRequest()
  {
    await using var host = await WeatherTestHost.StartAsync(
      WorkerHost.Build(WeatherTestHost.Arguments, WeatherTestHost.Configure));
    using var client = host.CreateClient();

    using var response = await client.PostAsJsonAsync(
      "api/v1/jobs/",
      new WeatherForecast(" ", new DateOnly(2026, 12, 3), 18, "Cloudy"),
      WeatherJsonContext.Default.WeatherForecast);

    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
  }
}
