namespace Kritikos.OTEL.WeatherEnrichment;

using Kritikos.AspNetCore.WeatherSample;

/// <summary>Hosts forecast enrichment and notification submission.</summary>
public static class EnrichmentHost
{
  /// <summary>Runs the enrichment service.</summary>
  /// <param name="args">Host arguments.</param>
  /// <returns>The host's lifetime.</returns>
  public static Task Main(string[] args) => Build(args).RunAsync();

  /// <summary>Builds the enrichment host without contacting its dependencies.</summary>
  /// <param name="args">Host arguments.</param>
  /// <param name="configure">Optional host customization.</param>
  /// <returns>The configured application.</returns>
  public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
  {
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
      Args = args,
      ApplicationName = typeof(EnrichmentHost).Assembly.GetName().Name,
    });
    builder.AddWeatherSample();
    builder.Services.AddOptions<AdviceModelOptions>()
      .BindConfiguration(AdviceModelOptions.Section)
      .Validate(AdviceModelOptions.IsValid, AdviceModelOptions.Requirement)
      .ValidateOnStart();
    builder.Services.AddSingleton<AdviceModel>();
    builder.AddWeatherClient("Lookup", "http://localhost:5181");
    builder.AddWeatherClient("Worker", "http://localhost:5183");
    configure?.Invoke(builder);
    var app = builder.Build();
    app.UseWeatherSample();
    app.MapEnrichmentEndpoints();
    return app;
  }
}
