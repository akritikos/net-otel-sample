# OTEL.WeatherWorker

HTTP intake and a background consumer demonstrate explicit asynchronous trace continuation without a broker.

## Getting Started

From the repository root:

```powershell
dotnet run --project src\OTEL.WeatherWorker --no-launch-profile -- --urls http://localhost:5183
```

The `weather-worker` Compose service uses the Web SDK/runtime because it exposes HTTP intake; it listens on container port 8080.

## Capabilities

- `POST /api/v1/jobs/` accepts the shared forecast JSON contract and returns 202 without waiting for processing.
- Blank or over-100-character cities return 400 Problem Details; a missing request body is rejected by ASP.NET Core.
- The single-reader channel holds at most 100 waiting jobs. A full queue returns 503 Problem Details and a warning, with no silent dropping.
- Each job captures the `QueueForecast` producer's `ActivityContext`, not the live `Activity`, `HttpContext`, or a scoped dependency.
- The hosted consumer creates `ProcessForecast` with `ActivityKind.Consumer` and that explicit parent, renders the forecast for every simulated subscriber, then emits a trace-correlated log with the subscriber count and the rendered size.
- Rendering serializes one JSON message per subscriber, with temperatures in degrees Celsius for even-numbered subscribers and Fahrenheit for odd-numbered ones. With the default 100,000 subscribers it takes about 15 ms of CPU and allocates every message, so the worker's allocation profile shows `NotificationRenderer`; shutdown stops it between subscribers. `ProcessForecast` records the subscriber count in `kritikos.notification.subscribers` and carries its own `pyroscope.profile.id`.
- `/health` is excluded from traces; OpenAPI is available in Development.

## Configuration

| Key | Default | Purpose |
| --- | --- | --- |
| `Notifications__Subscribers` | `100000` | Subscribers who receive each forecast, from 1 to 1,000,000; CPU time and allocations grow linearly. The host refuses to start with a value outside that range. |

`OTEL_EXPORTER_OTLP_ENDPOINT` enables export of all three signals to your existing collector; protocol defaults to gRPC. Resource identity is `Kritikos.OTEL.WeatherWorker` with the host's informational version. The producer/consumer source is `Kritikos.OTEL.WeatherWorker.Notifications`.

The [entry API guide](../OTEL.WebSample/README.md) shows how to generate requests spanning all four services and find their correlated logs.

## Caveats

> [!WARNING]
> Jobs are process-local, non-durable, and not retried. Shutdown cancels processing rather than draining the queue. A 202 response promises acceptance only; restart/shutdown loses queued jobs. This sample renders notifications and discards them rather than contacting an external notification provider.
