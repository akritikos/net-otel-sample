namespace Kritikos.OTEL.WeatherWorker;

using Kritikos.AspNetCore.WeatherSample;

/// <summary>Hosts a bounded HTTP job queue and its background consumer.</summary>
public static class WorkerHost
{
  /// <summary>Runs the worker host.</summary>
  /// <param name="args">Host arguments.</param>
  /// <returns>The host's lifetime.</returns>
  public static Task Main(string[] args) => Build(args).RunAsync();

  /// <summary>Builds the worker host without starting the consumer.</summary>
  /// <param name="args">Host arguments.</param>
  /// <param name="configure">Optional host customization.</param>
  /// <returns>The configured application.</returns>
  public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
  {
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
      Args = args,
      ApplicationName = typeof(WorkerHost).Assembly.GetName().Name,
    });
    builder.AddWeatherSample();
    builder.Services.AddOptions<NotificationOptions>()
      .BindConfiguration(NotificationOptions.Section)
      .Validate(NotificationOptions.IsValid, NotificationOptions.Requirement)
      .ValidateOnStart();
    builder.Services.AddSingleton<NotificationRenderer>();
    builder.Services.AddSingleton<ForecastQueue>();
    builder.Services.AddHostedService<ForecastWorker>();
    configure?.Invoke(builder);
    var app = builder.Build();
    app.UseWeatherSample();
    app.MapJobEndpoints();
    return app;
  }
}
