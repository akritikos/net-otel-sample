namespace Kritikos.AspNetCore.WeatherSample;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>Reflection-free serialization for the inter-service contract.</summary>
[JsonSerializable(typeof(WeatherForecast))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
public sealed partial class WeatherJsonContext : JsonSerializerContext;
