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
- A deliberately CPU-bound model produces the forecast: it simulates an ensemble of possible mornings minute by minute, with a temperature anomaly that drifts and fades and a condition that can change every hour, then reports the ensemble's mean noon temperature and most common condition: `Sunny`, `Cloudy`, `Rainy` or `Stormy`. The city alone fixes its climate and the city and date fix the day's weather, so a city's forecast changes daily but is repeatable within a day, whatever the letter case or surrounding spaces of the city.
- With the default 3,500 ensemble members, a forecast takes about 50 ms of CPU; a cancelled request stops it between members.
- Missing, blank, or over-100-character city input returns 400 Problem Details.
- `/health` is excluded from traces; OpenAPI is available at `/openapi/v1.json` in Development.

## Configuration

| Key | Default | Purpose |
| --- | --- | --- |
| `ForecastModel__EnsembleMembers` | `3500` | Mornings simulated per forecast, from 1 to 100,000; CPU time grows linearly. The host refuses to start with a value outside that range. |

Set `OTEL_EXPORTER_OTLP_ENDPOINT` to an existing collector to export traces, metrics, and logs; the default protocol is gRPC. No exporter is registered when the endpoint is unset. Resource identity is `Kritikos.OTEL.WeatherLookup` with the host's informational version. Custom spans use `Kritikos.OTEL.WeatherLookup.Lookup`: `LookupWeather` covers the lookup and its child `ComputeForecast` covers the model, with the ensemble size in `kritikos.forecast.ensemble_members`. `ComputeForecast` carries its own `pyroscope.profile.id`, so its span profile shows the model's code. User-supplied cities are not custom span attributes or application log fields.

> [!NOTE]
> This is synthetic weather data, not a live weather integration.
