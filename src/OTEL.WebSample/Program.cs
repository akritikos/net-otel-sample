#pragma warning disable CA5394
namespace Kritikos.OTEL.WebSample;

using Kritikos.AspNetCore.WeatherSample;

/// <summary>Hosts the entry API and its existing observability demonstrations.</summary>
public sealed class Program
{
  /// <summary>Initializes a new instance of the <see cref="Program"/> class.</summary>
  private Program()
  {
  }

  /// <summary>Runs the entry API.</summary>
  /// <param name="args">Host arguments.</param>
  /// <returns>The host's lifetime.</returns>
  public static Task Main(string[] args) => Build(args).RunAsync();

  /// <summary>Builds the entry API without contacting downstream services.</summary>
  /// <param name="args">Host arguments.</param>
  /// <param name="configure">Optional host customization.</param>
  /// <returns>The configured application.</returns>
  public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
  {
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
      Args = args,
      ApplicationName = typeof(Program).Assembly.GetName().Name,
    });

    builder.AddWeatherSample();
    builder.AddWeatherClient("Enrichment", "http://localhost:5182");
    configure?.Invoke(builder);

    var app = builder.Build();

    app.UseWeatherSample();
    app.UseHttpsRedirection();
    app.MapForecastEndpoints();

    var summaries = new[]
    {
      "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching",
    };

    var cities = new[]
    {
      "London", "Paris", "Tokyo", "New York", "Sydney", "Berlin", "Mumbai", "Cairo", "São Paulo", "Toronto",
    };
    var conditions = new[] { "Sunny", "Cloudy", "Rainy", "Stormy", "Snowy", "Windy", "Foggy", "Clear" };

    app.MapGet("/weatherforecast", (ILogger<Program> logger) =>
    {
      logger.LogInformation("Generating weather forecast for all cities");
      var forecasts = Enumerable.Range(0, 5)
        .Select(_ =>
        {
          var city = cities[Random.Shared.Next(cities.Length)];
          return new
          {
            City = city,
            Date = DateOnly.FromDateTime(DateTime.Now.AddDays(Random.Shared.Next(7))),
            TemperatureC = Random.Shared.Next(-20, 45),
            Condition = conditions[Random.Shared.Next(conditions.Length)],
          };
        });
      return Results.Ok(forecasts);
    });

    app.MapGet("/internal/lookup", async (string? city, ILogger<Program> logger) =>
    {
      using var activity = Telemetry.Source.StartActivity("InternalLookup");
      logger.LogDebug("Internal lookup for {City}", city);
      await Task.Delay(Random.Shared.Next(5, 50));
      return Results.Ok(new { Source = "cache", City = city });
    });

    app.MapGet("/slow", async (ILogger<Program> logger) =>
    {
      using var activity = Telemetry.Source.StartActivity("SlowOperation");
      var delay = Random.Shared.Next(500, 3000);
      activity?.SetTag("delay_ms", delay);

      logger.LogWarning("Slow endpoint hit, delay: {Delay}ms", delay);
      await Task.Delay(delay);

      return Results.Ok(new { Slow = true, DelayMs = delay });
    });

    app.MapGet("/error", (ILogger<Program> logger) =>
    {
      var roll = Random.Shared.Next(3);
      if (roll == 0)
      {
        logger.LogError("Simulated server error");
        return Results.StatusCode(500);
      }

      if (roll == 1)
      {
        logger.LogWarning("Simulated not found");
        return Results.NotFound();
      }

      logger.LogInformation("Error endpoint - no error this time");
      return Results.Ok(new { Error = false });
    });

    return app;
  }
}
