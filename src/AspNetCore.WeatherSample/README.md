# AspNetCore.WeatherSample

Host-internal .NET 11 support for the [weather tracing demonstration](../OTEL.WebSample/README.md), extracted from the entry host's existing telemetry registration.

## Capabilities

- `AddWeatherSample()` collects ASP.NET Core, HTTP client, runtime, and `Kritikos.*` telemetry with one registration per host.
- Pyroscope's span processor adds `pyroscope.profile.id` to spans without a parent in the host, such as server and consumer spans, and to the direct children of spans that continue another service's trace. When the host runs under the [Pyroscope .NET profiler][span-profiles], the CPU samples taken during those spans carry that ID; otherwise the tag matches no profile. The `Pyroscope` package pinned in `Directory.Packages.props` must share its major.minor version with that profiler.
- Resources use the host assembly name and GitVersion-generated informational version, including for exported logs.
- An optional `OTEL_EXPORTER_OTLP_ENDPOINT` enables one all-signal OTLP exporter; protocol defaults to gRPC. No console exporter or sampler override is added.
- `AddWeatherClient()` configures named downstream clients with a 10-second timeout and no retries.
- `UseWeatherSample()` adds Problem Details error handling, untraced health checks, and Development-only OpenAPI.
- `StartProfiledActivity()` starts a span for CPU-bound work with the current span's context as an explicit parent. The span stays nested in the trace but has no parent `Activity`, so Pyroscope's span processor gives it its own `pyroscope.profile.id` and marks the thread that runs the work, even after an `await`. When it ends, the enclosing span's remaining work belongs to no span profile.
- `SimulationRandom` seeds the simulated weather models from a text key's SHA-256 hash, so a key yields the same numbers in every process.
- `WeatherForecast` and `WeatherJsonContext` define the shared, source-generated JSON contract; each host owns its own component source.

## Caveats

> [!NOTE]
> This is an unpackable sample-support project, not a general service-defaults package. Traces redact inbound `url.path` to the matched route template and exported log scopes are disabled; use only synthetic city inputs because framework HTTP diagnostics can still include request URLs. The sample preserves trace-based metric exemplars from the original host.

[span-profiles]: https://grafana.com/docs/pyroscope/latest/configure-client/trace-span-profiles/dotnet-span-profiles/
