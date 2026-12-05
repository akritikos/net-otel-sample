# OTEL.WeatherLookup

Simulated downstream weather provider for the [distributed tracing demonstration](../OTEL.WebSample/README.md).

## Getting Started

From the repository root:

```powershell
dotnet run --project src\OTEL.WeatherLookup --no-launch-profile -- --urls http://localhost:5181
```

The `weather-lookup` Compose service builds this project with the shared Docker pipeline and listens on container port 8080.

## Capabilities

- `GET /api/v1/lookups/?city=London` returns `city`, UTC `date`, `temperatureC`, `condition`, and a nullable `recommendation`.
- A deterministic 18 C, cloudy observation and a cancellable 20 ms simulated lookup make enrichment examples repeatable.
- Missing, blank, or over-100-character city input returns 400 Problem Details.
- `/health` is excluded from traces; OpenAPI is available at `/openapi/v1.json` in Development.

## Configuration

Set `OTEL_EXPORTER_OTLP_ENDPOINT` to an existing collector to export traces, metrics, and logs; the default protocol is gRPC. No exporter is registered when the endpoint is unset. Resource identity is `Kritikos.OTEL.WeatherLookup` with the host's informational version. Custom spans use `Kritikos.OTEL.WeatherLookup.Lookup`, including `LookupWeather`; user-supplied cities are not custom span attributes or application log fields.

> [!NOTE]
> This is synthetic weather data, not a live weather integration.
