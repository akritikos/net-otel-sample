# OTEL.WeatherEnrichment

Adds forecast advice and submits notification work for the [distributed tracing demonstration](../OTEL.WebSample/README.md).

## Getting Started

Start the [lookup](../OTEL.WeatherLookup/README.md) and [worker](../OTEL.WeatherWorker/README.md), then run from the repository root:

```powershell
dotnet run --project src\OTEL.WeatherEnrichment --no-launch-profile -- --urls http://localhost:5182
```

The `weather-enrichment` Compose service listens on container port 8080.

## Capabilities

- `GET /api/v1/enrichments/?city=London` calls lookup, adds advice, then submits the enriched forecast to the worker before returning it.
- Temperatures below 10 C get warm-coat advice; other temperatures get outdoor advice.
- Missing, blank, or over-100-character city input returns 400 Problem Details.
- Downstream transport errors, including a full worker queue, return 502 Problem Details; downstream timeouts return 504. Failure is not disguised as an un-enriched forecast.
- `/health` is excluded from traces; OpenAPI is available in Development.

## Configuration

| Key | Local default | Compose value |
| --- | --- | --- |
| `Services__Lookup` | `http://localhost:5181` | `http://weather-lookup:8080` |
| `Services__Worker` | `http://localhost:5183` | `http://weather-worker:8080` |

Clients time out after 10 seconds, honor request cancellation, and never retry, including job POSTs. A lost response can leave the outcome of an accepted job uncertain.

Set `OTEL_EXPORTER_OTLP_ENDPOINT` to an existing collector for OTLP export (gRPC by default). Resource identity is `Kritikos.OTEL.WeatherEnrichment` with the host's informational version. `EnrichForecast` uses source `Kritikos.OTEL.WeatherEnrichment.Enrichment`; instrumented HTTP calls propagate the current W3C context automatically.

> [!WARNING]
> This GET endpoint deliberately schedules simulated background work to illustrate trace continuation. Do not copy this side effect into a production read API.
