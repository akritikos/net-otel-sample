namespace Kritikos.AspNetCore.WeatherSample;

using System.Reflection;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

using Pyroscope.OpenTelemetry;

/// <summary>Shared hosting and telemetry configuration for the weather demonstration.</summary>
public static class WeatherSampleHosting
{
  /// <summary>Registers telemetry using the host assembly's identity.</summary>
  /// <param name="builder">The host builder.</param>
  /// <remarks>
  /// Pyroscope's span processor adds <c>pyroscope.profile.id</c> to spans without a parent in this process, such as
  /// server and consumer spans, and to the direct children of spans that continue another service's trace. With the
  /// Pyroscope profiler attached, the CPU samples taken during those spans carry that ID, so Grafana can open a span's
  /// profile; without it, the tag matches no profile.
  /// </remarks>
  public static void AddWeatherSample(this IHostApplicationBuilder builder)
  {
    ArgumentNullException.ThrowIfNull(builder);
    var assembly = Assembly.Load(new AssemblyName(builder.Environment.ApplicationName));
    var name = assembly.GetName().Name ?? throw new InvalidOperationException("The host assembly has no name.");
    var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
      ?? throw new InvalidOperationException("The host assembly has no informational version.");

    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<DownstreamExceptionHandler>();
    builder.Services.AddOpenApi();
    builder.Services.ConfigureHttpJsonOptions(options =>
      options.SerializerOptions.TypeInfoResolverChain.Insert(0, WeatherJsonContext.Default));

    var telemetry = builder.Services.AddOpenTelemetry()
      .ConfigureResource(resource => resource
        .AddService(name, serviceVersion: version)
        .AddAttributes([new KeyValuePair<string, object>("deployment.environment", builder.Environment.EnvironmentName)]))
      .WithTracing(trace => trace
        .AddSource("Kritikos.*")
        .AddAspNetCoreInstrumentation(options =>
        {
          options.Filter = context => !context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);
          options.EnrichWithHttpResponse = (activity, response) =>
          {
            if (response.HttpContext.GetEndpoint() is Microsoft.AspNetCore.Routing.RouteEndpoint endpoint)
            {
              activity.SetTag("url.path", endpoint.RoutePattern.RawText);
            }
          };
        })
        .AddHttpClientInstrumentation()
        .AddProcessor(new PyroscopeSpanProcessor()))
      .WithMetrics(metrics => metrics
        .SetExemplarFilter(ExemplarFilterType.TraceBased)
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation());

    builder.Logging.AddOpenTelemetry(options =>
    {
      options.IncludeFormattedMessage = true;
      options.IncludeScopes = false;
      options.ParseStateValues = true;
    });

    if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
    {
      telemetry.UseOtlpExporter();
    }
  }

  /// <summary>Registers a downstream client without mutation retries.</summary>
  /// <param name="builder">The host builder.</param>
  /// <param name="name">The client and configuration key name.</param>
  /// <param name="defaultAddress">The local development address.</param>
  public static void AddWeatherClient(this IHostApplicationBuilder builder, string name, string defaultAddress)
  {
    ArgumentNullException.ThrowIfNull(builder);
    builder.Services.AddHttpClient(name, client =>
    {
      client.BaseAddress = new Uri(builder.Configuration[$"Services:{name}"] ?? defaultAddress);
      client.Timeout = TimeSpan.FromSeconds(10);
    });
  }

  /// <summary>Configures error responses and development OpenAPI without contacting downstream services.</summary>
  /// <param name="app">The application.</param>
  public static void UseWeatherSample(this WebApplication app)
  {
    ArgumentNullException.ThrowIfNull(app);
    app.UseExceptionHandler();
    app.UseStatusCodePages();
    if (app.Environment.IsDevelopment())
    {
      app.MapOpenApi().AllowAnonymous();
    }

    app.MapGet("/health", () => TypedResults.Ok("healthy")).AllowAnonymous();
  }
}
