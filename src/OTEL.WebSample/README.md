# OTEL.WebSample

Entry API for a four-service distributed tracing demonstration on .NET 11.

## Getting Started

From the repository root, start the services in separate terminals:

```powershell
dotnet run --project src\OTEL.WeatherLookup --no-launch-profile -- --urls http://localhost:5181
dotnet run --project src\OTEL.WeatherWorker --no-launch-profile -- --urls http://localhost:5183
dotnet run --project src\OTEL.WeatherEnrichment --no-launch-profile -- --urls http://localhost:5182
dotnet run --project src\OTEL.WebSample --no-launch-profile -- --urls http://localhost:5180
```

Set `OTEL_EXPORTER_OTLP_ENDPOINT` to your existing collector's gRPC endpoint in each terminal before starting its service. Without that setting, services run without an OTLP exporter. No collector is started by these commands.

Alternatively, `docker compose up --build` runs the four services and the existing traffic generator, which exercises the distributed paths automatically. The three downstream images build after `otel-sample`, so building any of them also builds `otel-sample`; `compose.yaml` explains why. Compose uses internal port 8080; no host ports are published. To exercise it manually from a host, add a local Compose override publishing the entry service's port.

Under Compose, every .NET service also loads the [Pyroscope .NET profiler][pyroscope-dotnet], which the one-shot `pyroscope-dotnet` service downloads and checks. Each service sends CPU, exception, allocation and lock-contention profiles to `http://host.docker.internal:4040` with its OpenTelemetry `service.name`, such as `Kritikos.OTEL.WeatherLookup`, as the Pyroscope application name, so profiles and traces share a service identity. Compose sets these values in its `x-otel-pyroscope` anchor.

Server and consumer spans carry a `pyroscope.profile.id` attribute, so Grafana can open the CPU profile of a span. Most spans wait on other services, so their profiles hold few samples. `ComputeForecast` in the lookup, `ScoreAdvice` in the enrichment and `ProcessForecast` in the worker run deliberately CPU-bound simulations of about 50, 20 and 15 ms, so their profiles show the sample's own code. The [Grafana dashboards](../../grafana/README.md) walk through this and the other correlations between traces, metrics, logs and profiles; they select the four services by `service.name`.

## Capabilities

```mermaid
flowchart LR
  WebSample -->|HTTP GET| Enrichment
  Enrichment -->|HTTP GET| Lookup
  Enrichment -->|HTTP POST| Worker
  Worker -->|captured producer context| BackgroundConsumer
```

- `/weatherforecast/{city}` and `/api/v1/weatherforecasts/{city}` return a lookup observation plus enrichment advice, after the worker accepts a notification.
- `/chain` exercises the same service graph and preserves its `chain`, `city`, and serialized `result` envelope.
- `/weatherforecast`, `/internal/lookup`, `/slow`, `/error`, and `/health` remain standalone demonstrations. The internal lookup is no longer used as a substitute for a second service.
- The [lookup](../OTEL.WeatherLookup/README.md), [enrichment](../OTEL.WeatherEnrichment/README.md), and [worker](../OTEL.WeatherWorker/README.md) run as distinct processes with distinct `service.name` resources.

## Configuration

| Key | Default / purpose |
| --- | --- |
| `Services__Enrichment` | `http://localhost:5182`; Compose sets `http://weather-enrichment:8080` |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Optional existing collector endpoint; Compose sets `http://host.docker.internal:4317` |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | `grpc` by default |
| `OTEL_TRACES_SAMPLER`, `OTEL_TRACES_SAMPLER_ARG` | Standard SDK sampling configuration; default parent-based always-on |

All inter-service clients have a 10-second request timeout, propagate cancellation, and do not retry. Downstream transport failures return 502 Problem Details, and downstream timeouts return 504. A rejected worker submission fails the foreground request rather than returning a synthetic success.

## Usage Examples

```powershell
Invoke-RestMethod http://localhost:5180/weatherforecast/London
Invoke-RestMethod http://localhost:5180/chain
```

In your tracing backend, find `Kritikos.OTEL.WebSample` and inspect a city request. Expect HTTP client/server pairs across the four services, with `GetCityWeather` (or `ChainRequest`), `EnrichForecast`, `ScoreAdvice`, `LookupWeather`, `ComputeForecast`, `QueueForecast`, and `ProcessForecast` sharing one trace ID. The consumer's parent is `QueueForecast`, not an unrelated background root; processing can finish after the HTTP response. Worker notification logs carry the consumer's trace and span identifiers.

Service graph generation is backend-specific: enable its span-derived service graph capability if required. Registering multiple resources alone does not configure a backend's graph processor. For Grafana with Tempo, the [dashboards README](../../grafana/README.md) lists the settings.

## Caveats

> [!WARNING]
> The notification queue is in memory. An accepted job is not a durable delivery guarantee; queued jobs are lost on restart or shutdown, and notifications are only rendered, never sent. The public, anonymous sample endpoints are not a production deployment configuration.

> [!NOTE]
> The isolated regression tests exercise real loopback HTTP calls, verify span parentage, host resource identities, and exported worker log correlation without contacting a collector. Seeing the graph in your own backend still requires verifying its ingestion and service graph configuration.

[pyroscope-dotnet]: https://grafana.com/docs/pyroscope/latest/configure-client/language-sdks/dotnet/
