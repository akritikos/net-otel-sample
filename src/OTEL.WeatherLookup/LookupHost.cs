namespace Kritikos.OTEL.WeatherLookup;

using Kritikos.AspNetCore.WeatherSample;

/// <summary>Hosts the simulated weather data provider.</summary>
public static class LookupHost
{
  /// <summary>Runs the lookup service.</summary>
  /// <param name="args">Host arguments.</param>
  /// <returns>The host's lifetime.</returns>
  public static Task Main(string[] args) => Build(args).RunAsync();

  /// <summary>Builds the lookup host without making network calls.</summary>
  /// <param name="args">Host arguments.</param>
  /// <param name="configure">Optional host customization.</param>
  /// <returns>The configured application.</returns>
  public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
  {
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
      Args = args,
      ApplicationName = typeof(LookupHost).Assembly.GetName().Name,
    });
    builder.AddWeatherSample();
    builder.Services.AddOptions<ForecastModelOptions>()
      .BindConfiguration(ForecastModelOptions.Section)
      .Validate(ForecastModelOptions.IsValid, ForecastModelOptions.Requirement)
      .ValidateOnStart();
    builder.Services.AddSingleton<ForecastModel>();
    configure?.Invoke(builder);
    var app = builder.Build();
    app.UseWeatherSample();
    app.MapLookupEndpoints();
    return app;
  }
}
