namespace Kritikos.OTEL.SampleTests;

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using System.Text.Json;

using Kritikos.OTEL.TestSupport;
using Kritikos.OTEL.WeatherEnrichment;
using Kritikos.OTEL.WeatherLookup;
using Kritikos.OTEL.WeatherWorker;
using Kritikos.OTEL.WebSample;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;

[NotInParallel]
public class DistributedForecastTests
{
  private static readonly string[] Advice =
    ["Wear a warm coat.", "Take an umbrella.", "Stay in the shade.", "Enjoy the outdoors."];

  [Test]
  [Arguments("/weatherforecast/New%20York", "New York")]
  [Arguments("/api/v1/weatherforecasts/London", "London")]
  [Arguments("/chain", "London")]
  public async Task GetForecast_ServiceChain_PreservesTraceParentsAndCorrelatedLogs(string route, string city)
  {
    var spans = new SpanCollection();
    var workerLogs = new LogCollection();
    await using var worker = await WeatherTestHost.StartAsync(WorkerHost.Build(
      WeatherTestHost.Arguments, builder =>
      {
        WeatherTestHost.Configure(builder);
        builder.Logging.AddOpenTelemetry(options => options.AddInMemoryExporter(workerLogs));
      }));
    await using var lookup = await WeatherTestHost.StartAsync(
      LookupHost.Build(WeatherTestHost.Arguments, WeatherTestHost.Configure));
    await using var enrichment = await WeatherTestHost.StartAsync(EnrichmentHost.Build(
      WeatherTestHost.Arguments, builder =>
      {
        WeatherTestHost.Configure(builder);
        builder.Configuration["Services:Lookup"] = lookup.Address;
        builder.Configuration["Services:Worker"] = worker.Address;
      }));
    await using var entry = await WeatherTestHost.StartAsync(Program.Build(
      WeatherTestHost.Arguments, builder =>
      {
        WeatherTestHost.Configure(builder);
        builder.Configuration["Services:Enrichment"] = enrichment.Address;
        builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(spans));
      }));
    using var client = entry.CreateClient();
    using var root = new Activity("scenario");
    root.SetIdFormat(ActivityIdFormat.W3C).Start();

    using var response = await client.GetAsync(new Uri(route, UriKind.Relative));
    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    await Assert.That(body.RootElement.GetProperty("city").GetString()).IsEqualTo(city);
    if (route == "/chain")
    {
      await Assert.That(body.RootElement.GetProperty("chain").GetBoolean()).IsTrue();
      using var forecast = JsonDocument.Parse(body.RootElement.GetProperty("result").GetString() ?? string.Empty);
      await Assert.That(Advice.Contains(forecast.RootElement.GetProperty("recommendation").GetString())).IsTrue();
    }
    else
    {
      await Assert.That(Advice.Contains(body.RootElement.GetProperty("recommendation").GetString())).IsTrue();
    }

    var consumer = await spans.Processed.Task.WaitAsync(TimeSpan.FromSeconds(10));
    await Assert.That(entry.Application.Services.GetRequiredService<TracerProvider>().ForceFlush()).IsTrue();
    var trace = spans.Snapshot().Where(span => span.TraceId == root.TraceId).ToArray();
    var producer = trace.Single(span => span.OperationName == "QueueForecast");
    var enriched = trace.Single(span => span.OperationName == "EnrichForecast");
    var observation = trace.Single(span => span.OperationName == "LookupWeather");
    var computed = trace.Single(span => span.OperationName == "ComputeForecast");
    var scored = trace.Single(span => span.OperationName == "ScoreAdvice");
    var servers = trace.Where(span => span.Kind == ActivityKind.Server).ToArray();
    var clients = trace.Where(span => span.Kind == ActivityKind.Client).ToArray();

    await Assert.That(servers.Length).IsEqualTo(4);
    await Assert.That(clients.Length).IsEqualTo(4);
    foreach (var server in servers)
    {
      await Assert.That(clients.Any(span => span.SpanId == server.ParentSpanId)).IsTrue();
      await Assert.That(server.GetTagItem("pyroscope.profile.id")).IsEqualTo(server.SpanId.ToString());
    }

    foreach (var profiled in new[] { consumer, computed, scored })
    {
      await Assert.That(profiled.GetTagItem("pyroscope.profile.id")).IsEqualTo(profiled.SpanId.ToString());
    }

    await Assert.That(consumer.TraceId).IsEqualTo(root.TraceId);
    await Assert.That(consumer.ParentSpanId).IsEqualTo(producer.SpanId);
    await Assert.That(computed.ParentSpanId).IsEqualTo(observation.SpanId);
    await Assert.That(scored.ParentSpanId).IsEqualTo(enriched.SpanId);
    await Assert.That(enriched.ParentSpanId).IsEqualTo(
      servers.Single(span => span.GetTagItem("http.route")?.ToString() == "/api/v1/enrichments/").SpanId);
    await Assert.That(observation.ParentSpanId).IsEqualTo(
      servers.Single(span => span.GetTagItem("http.route")?.ToString() == "/api/v1/lookups/").SpanId);
    await Assert.That(trace.Any(span => span.OperationName == (route == "/chain" ? "ChainRequest" : "GetCityWeather"))).IsTrue();

    await Assert.That(worker.Application.Services.GetRequiredService<LoggerProvider>().ForceFlush()).IsTrue();
    var workerResource = worker.Application.Services.GetRequiredService<LoggerProvider>()
      .GetResource().Attributes.ToDictionary(pair => pair.Key, pair => pair.Value);
    await Assert.That(workerResource["service.name"]).IsEqualTo(typeof(WorkerHost).Assembly.GetName().Name);

    await Assert.That(workerLogs.Snapshot().Any(log =>
      log.TraceId == root.TraceId && log.SpanId == consumer.SpanId)).IsTrue();

    foreach (var host in new[] { entry, enrichment, lookup, worker })
    {
      var provider = host.Application.Services.GetRequiredService<TracerProvider>();
      var resource = provider.GetResource().Attributes.ToDictionary(pair => pair.Key, pair => pair.Value);
      var assembly = System.Reflection.Assembly.Load(host.Application.Environment.ApplicationName);
      await Assert.That(resource["service.name"]).IsEqualTo(assembly.GetName().Name);
      await Assert.That(resource["service.version"]).IsEqualTo(
        assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
          .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion);
    }
  }

  [Test]
  public async Task GetInternalLookup_BuiltHost_PreservesExistingCustomSpans()
  {
    var spans = new SpanCollection();
    await using var host = await WeatherTestHost.StartAsync(Program.Build(WeatherTestHost.Arguments, builder =>
    {
      WeatherTestHost.Configure(builder);
      builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(spans));
    }));
    using var client = host.CreateClient();

    using var response = await client.GetAsync(new Uri("/internal/lookup?city=London", UriKind.Relative));
    await Assert.That(host.Application.Services.GetRequiredService<TracerProvider>().ForceFlush()).IsTrue();

    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    await Assert.That(spans.Snapshot().Any(span => span.OperationName == "InternalLookup")).IsTrue();
  }

  [Test]
  public async Task GetForecast_EnrichmentUnavailable_ReturnsProblemInsteadOfSyntheticSuccess()
  {
    var spans = new SpanCollection();
    await using var host = await WeatherTestHost.StartAsync(Program.Build(WeatherTestHost.Arguments, builder =>
    {
      WeatherTestHost.Configure(builder);
      builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(spans));
      builder.Services.AddHttpClient("Enrichment").ConfigurePrimaryHttpMessageHandler(
        () => new UnavailableHandler());
    }));
    using var client = host.CreateClient();

    using var response = await client.GetAsync(new Uri("/weatherforecast/London", UriKind.Relative));

    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadGateway);
    await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("application/problem+json");
    await Assert.That(host.Application.Services.GetRequiredService<TracerProvider>().ForceFlush()).IsTrue();
    var operation = spans.Snapshot().Single(span => span.OperationName == "GetCityWeather");
    await Assert.That(operation.Status).IsEqualTo(ActivityStatusCode.Error);
    await Assert.That(operation.Events.Any()).IsTrue();
  }

  private sealed class UnavailableHandler : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      throw new HttpRequestException("Simulated unavailable service.");
  }

  private sealed class SpanCollection : Collection<Activity>
  {
    internal TaskCompletionSource<Activity> Processed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal Activity[] Snapshot()
    {
      lock (Items)
      {
        return [.. Items];
      }
    }

    protected override void InsertItem(int index, Activity item)
    {
      lock (Items)
      {
        base.InsertItem(Count, item);
      }

      if (item.OperationName == "ProcessForecast")
      {
        Processed.TrySetResult(item);
      }
    }
  }

  private sealed class LogCollection : Collection<LogRecord>
  {
    internal LogRecord[] Snapshot()
    {
      lock (Items)
      {
        return [.. Items];
      }
    }

    protected override void InsertItem(int index, LogRecord item)
    {
      lock (Items)
      {
        base.InsertItem(Count, item);
      }
    }
  }
}
