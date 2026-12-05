namespace Kritikos.OTEL.WeatherWorker.Tests;

using System.Text.Json;

using Kritikos.AspNetCore.WeatherSample;

using Microsoft.Extensions.Options;

public class NotificationRendererTests
{
  private static readonly DateOnly Date = new(2026, 12, 3);

  [Test]
  [Arguments(18, "18 °C", "64 °F")]
  [Arguments(-18, "-18 °C", "0 °F")]
  [Arguments(-40, "-40 °C", "-40 °F")]
  public async Task Render_TwoSubscribers_RendersCelsiusThenFahrenheit(int celsius, string first, string second)
  {
    var renderer = CreateRenderer(subscribers: 2);
    var forecast = new WeatherForecast("London", Date, celsius, "Cloudy", "Enjoy the outdoors.");

    var bytes = renderer.Render(forecast, CancellationToken.None);

    await Assert.That(bytes).IsEqualTo(Size(0, first) + Size(1, second));
  }

  [Test]
  public void Render_CancelledToken_ThrowsOperationCanceledException()
  {
    var renderer = CreateRenderer(subscribers: 1);

    Assert.ThrowsExactly<OperationCanceledException>(() => renderer.Render(
      new WeatherForecast("London", Date, 18, "Cloudy"),
      new CancellationToken(canceled: true)));
  }

  private static NotificationRenderer CreateRenderer(int subscribers) =>
    new(Options.Create(new NotificationOptions { Subscribers = subscribers }));

  private static long Size(int subscriber, string temperature) => JsonSerializer.SerializeToUtf8Bytes(
    new WeatherNotification(subscriber, "London", Date, temperature, "Cloudy", "Enjoy the outdoors."),
    NotificationJsonContext.Default.WeatherNotification).Length;
}
