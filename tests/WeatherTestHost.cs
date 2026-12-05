namespace Kritikos.OTEL.TestSupport;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

internal sealed class WeatherTestHost(WebApplication application) : IAsyncDisposable
{
  internal static string[] Arguments => ["--OTEL_EXPORTER_OTLP_ENDPOINT=", "--environment=Production"];

  internal WebApplication Application => application;

  internal string Address => application.Urls.Single();

  public async ValueTask DisposeAsync()
  {
    await application.StopAsync();
    await application.DisposeAsync();
  }

  internal static void Configure(WebApplicationBuilder builder) =>
    builder.Logging.AddFilter<ConsoleLoggerProvider>(null, LogLevel.Warning);

  internal static async Task<WeatherTestHost> StartAsync(WebApplication application)
  {
    application.Urls.Clear();
    application.Urls.Add("http://127.0.0.1:0");
    try
    {
      await application.StartAsync();
      return new WeatherTestHost(application);
    }
    catch
    {
      await application.DisposeAsync();
      throw;
    }
  }

  internal HttpClient CreateClient() => new() { BaseAddress = new Uri(Address) };
}
