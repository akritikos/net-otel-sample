namespace Kritikos.OTEL.WeatherWorker;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>Reflection-free serialization for rendered notifications.</summary>
[JsonSerializable(typeof(WeatherNotification))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal sealed partial class NotificationJsonContext : JsonSerializerContext;
