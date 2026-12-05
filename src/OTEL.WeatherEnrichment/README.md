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
- A deliberately CPU-bound model chooses the advice: it simulates possible days around the forecast, hour by hour from 08:00 to 20:00, and counts the hours that feel colder than 8 C, feel hotter than 27 C or bring rain, whose chance follows the forecast condition. When one of those risks affects at least 40% of the simulated hours, the most frequent one gets `Wear a warm coat.`, `Stay in the shade.` or `Take an umbrella.`; otherwise the advice is `Enjoy the outdoors.` The forecast seeds the simulation, so the same forecast always gets the same advice.
- With the default 55,000 simulated days, scoring takes about 20 ms of CPU; a cancelled request stops it between days.
- Missing, blank, or over-100-character city input returns 400 Problem Details.
- Downstream transport errors, including a full worker queue, return 502 Problem Details; downstream timeouts return 504. Failure is not disguised as an un-enriched forecast.
- `/health` is excluded from traces; OpenAPI is available in Development.

## Configuration

| Key | Local default | Compose value |
| --- | --- | --- |
| `Services__Lookup` | `http://localhost:5181` | `http://weather-lookup:8080` |
| `Services__Worker` | `http://localhost:5183` | `http://weather-worker:8080` |
| `AdviceModel__Scenarios` | `55000` | Not set |

`AdviceModel__Scenarios` is the number of days simulated per forecast, from 1 to 1,000,000; CPU time grows linearly, and the host refuses to start with a value outside that range.

Clients time out after 10 seconds, honor request cancellation, and never retry, including job POSTs. A lost response can leave the outcome of an accepted job uncertain.

Set `OTEL_EXPORTER_OTLP_ENDPOINT` to an existing collector for OTLP export (gRPC by default). Resource identity is `Kritikos.OTEL.WeatherEnrichment` with the host's informational version. Source `Kritikos.OTEL.WeatherEnrichment.Enrichment` emits `EnrichForecast` and its child `ScoreAdvice`, which covers the model and records the simulated days in `kritikos.advice.scenarios`. `ScoreAdvice` carries its own `pyroscope.profile.id`, so its span profile shows the model's code even though it runs after an `await`. Instrumented HTTP calls propagate the current W3C context automatically.

> [!WARNING]
> This GET endpoint deliberately schedules simulated background work to illustrate trace continuation. Do not copy this side effect into a production read API.
