# AspNetCore.WeatherSample

Host-internal .NET 11 support for the [weather tracing demonstration](../OTEL.WebSample/README.md), extracted from the entry host's existing telemetry registration.

## Capabilities

- `AddWeatherSample()` collects ASP.NET Core, HTTP client, runtime, and `Kritikos.*` telemetry with one registration per host.
- Resources use the host assembly name and GitVersion-generated informational version, including for exported logs.
- An optional `OTEL_EXPORTER_OTLP_ENDPOINT` enables one all-signal OTLP exporter; protocol defaults to gRPC. No console exporter or sampler override is added.
- `AddWeatherClient()` configures named downstream clients with a 10-second timeout and no retries.
- `UseWeatherSample()` adds Problem Details error handling, untraced health checks, and Development-only OpenAPI.
- `WeatherForecast` and `WeatherJsonContext` define the shared, source-generated JSON contract; each host owns its own component source.

## Caveats

> [!NOTE]
> This is an unpackable sample-support project, not a general service-defaults package. Traces redact inbound `url.path` to the matched route template and exported log scopes are disabled; use only synthetic city inputs because framework HTTP diagnostics can still include request URLs. The sample preserves trace-based metric exemplars from the original host.
