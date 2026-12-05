# Grafana dashboards

Three importable dashboards that teach how this sample's traces, metrics, logs and profiles connect, by clicking through Grafana rather than writing queries.

## Getting Started

1. Run the sample with `docker compose up --build` from the repository root, so the four services send telemetry to your OTLP collector and profiles to Pyroscope; the [WebSample README](../src/OTEL.WebSample/README.md) describes the stack.
1. In Grafana, open **Dashboards**, select **New** > **Import**, upload [otel-sample-start.json](dashboards/otel-sample-start.json) and select **Import**. Repeat for [otel-sample-service.json](dashboards/otel-sample-service.json) and [otel-sample-trace.json](dashboards/otel-sample-trace.json).
1. Open **OTel Sample 1: Start here** and follow its text panel.

Each dashboard starts on your default data source of each type; the **Metrics**, **Logs**, **Traces** and **Profiles** selectors at the top switch them. The dashboards link to each other by UID, so keep the UIDs from the files when [importing][grafana-import].

The dashboards select the sample by the `service.name` of its four services, `Kritikos.OTEL.WebSample`, `Kritikos.OTEL.WeatherEnrichment`, `Kritikos.OTEL.WeatherLookup` and `Kritikos.OTEL.WeatherWorker`, so other services in the same backend never appear. They ignore `service.namespace`, because collector pipelines may overwrite it: an Alloy or OpenTelemetry Collector `transform` that stamps the host name on every resource is a common example.

## Capabilities

| Dashboard | What it teaches |
| --- | --- |
| **OTel Sample 1: Start here** | The service map Tempo derives from traces; request rate, server errors and p95 latency per service; exemplars that jump from a latency graph to the request behind it; warnings and errors that link to their traces. |
| **OTel Sample 2: Service** | One service from symptoms to causes: requests, errors and latency by route, its calls to other services, recent and failed traces, logs by level, CPU and allocation flame graphs, and .NET runtime metrics. |
| **OTel Sample 3: Follow a request** | One request across all four services: its trace, including the worker span that ends after the HTTP response, every log line written for it, and the links from a span to its logs, profile and metrics. |

Hover a panel's **(i)** icon for what it shows. The links at the top of each dashboard open the other dashboards and the Traces, Logs, Metrics and Profiles [Drilldown apps][drilldown], filtered to the sample's services or to the selected service.

## Configuration

The panels query Prometheus or Mimir, Loki, Tempo and Pyroscope directly; the jumps between signals come from data source settings. These settings were validated with Grafana 13.3 in the [grafana/otel-lgtm][otel-lgtm] image.

### Prerequisites

- **Service graphs**: Tempo's [metrics generator][tempo-metrics-generator] must run the [service-graphs][tempo-service-graphs] processor and write to the Prometheus data source; *Trace to metrics* also needs its span-metrics processor. Traces Drilldown needs [TraceQL metrics][traceql-metrics].
- **Metric labels**: the dashboards match metrics on `job`, which OpenTelemetry-to-Prometheus conversion sets to `service.name`, prefixed with `<service.namespace>/` when a namespace is set, such as `apollo/Kritikos.OTEL.WebSample`; either form works.
- **Exemplars**: Prometheus stores them only with `--enable-feature=exemplar-storage`, and Mimir only when [`max_global_exemplars_per_user`][mimir-exemplars] is above zero.
- **Log labels**: Loki's default [OTLP mapping][loki-otlp] provides `service_name` as a label and `trace_id`, `span_id` and `severity_text` as structured metadata.
- **Drilldown apps**: Grafana 13.2 and later include them; [install them as plugins][traces-drilldown-access] on earlier versions.
- **Tempo version**: 2.8 or later, for the [`most_recent` query hint][tempo-most-recent] that keeps the trace tables on the newest traces. Without the hint, Tempo returns the first 20 matches it finds, and the same search keeps returning the same, increasingly old traces.

> [!IMPORTANT]
> The .NET SDK exports metrics every 60 seconds, so set the Prometheus data source's **Scrape interval** to `60s`. With the default of 15 seconds, `$__rate_interval` can cover a single sample and rate panels show gaps.

### Correlations

| Data source | Setting | Value | Enables |
| --- | --- | --- | --- |
| Prometheus | **Exemplars** | Internal link to Tempo, label name `trace_id` | Exemplar dots open their trace |
| Loki | **Derived fields** | Type *Label*, label `trace_id`, internal link to Tempo | Log lines open their trace |
| Tempo | **Trace to logs** | Loki, tag `service.name` as `service_name`, the custom query below | *Related logs* on traces and spans |
| Tempo | **Trace to profiles** | Pyroscope, tag `service.name` as `service_name`, profile type `process_cpu` | *Profiles for this span* |
| Tempo | **Trace to metrics** | Prometheus, tag `service.name` as `service`, the span-metrics queries below | *Span rate* and *Span p95 latency* |
| Tempo | **Service graph**, **Node graph** | Prometheus; enabled | The service map and its node links |

Trace to logs needs the custom query because OpenTelemetry logs keep `trace_id` as structured metadata rather than in the log line. Trace to profiles maps `service.name` alone: a pipeline that rewrites `service.namespace` changes it on traces but not on profiles, and a mismatched tag leaves the profile link empty. The provisioned equivalent of the whole table follows; it lists only the correlation fields, so keep your data sources' URLs and authentication, and replace the UIDs with yours. See the [Tempo][tempo-datasource], [Prometheus][prometheus-datasource] and [Loki][loki-datasource] data source references for the matching UI fields.

```yaml
apiVersion: 1
datasources:
  - name: Prometheus
    type: prometheus
    uid: prometheus
    jsonData:
      timeInterval: 60s
      exemplarTraceIdDestinations:
        - name: trace_id
          datasourceUid: tempo
  - name: Loki
    type: loki
    uid: loki
    jsonData:
      derivedFields:
        - name: trace_id
          matcherType: label
          matcherRegex: trace_id
          datasourceUid: tempo
          url: '$${__value.raw}'
  - name: Tempo
    type: tempo
    uid: tempo
    jsonData:
      tracesToLogsV2:
        datasourceUid: loki
        tags:
          - key: service.name
            value: service_name
        customQuery: true
        query: '{$${__tags}} | trace_id = "$${__trace.traceId}"'
      tracesToProfiles:
        datasourceUid: pyroscope
        tags:
          - key: service.name
            value: service_name
        profileTypeId: process_cpu:cpu:nanoseconds:cpu:nanoseconds
      tracesToMetrics:
        datasourceUid: prometheus
        tags:
          - key: service.name
            value: service
        queries:
          - name: Span rate
            query: 'sum(rate(traces_spanmetrics_calls_total{$$__tags}[5m]))'
          - name: Span p95 latency
            query: 'histogram_quantile(0.95, sum by (le) (rate(traces_spanmetrics_latency_bucket{$$__tags}[5m])))'
      serviceMap:
        datasourceUid: prometheus
      nodeGraph:
        enabled: true
```

Provisioning files expand environment variables, hence `$$` for a literal `$`; type a single `$` in the UI.

## Usage Examples

Four paths from one signal to another, all without writing a query:

1. **Metric to trace**: on *Start here*, hover a dot in *p95 latency* and open the trace in its tooltip.
1. **Log to trace**: expand a line in *Warnings and errors* and follow the `trace_id` link.
1. **Service to traces**: select a node in the service map and choose *View traces*.
1. **Trace to logs, profiles and metrics**: on *Follow a request*, pick a request, open a span and use its **Links** menu.

## Caveats

> [!NOTE]
> - The four service names are written into the dashboards: the **Services** and **Service** variables, and the queries and Traces Drilldown link of *Follow a request*. Add a new service's name there too. Two copies of the sample that report to one backend show as one.
> - A [span profile][span-profiles] holds only the CPU samples taken while its span ran, so spans that wait on other services hold few. `ComputeForecast`, `ScoreAdvice` and `ProcessForecast` run simulated CPU-bound work: during validation, each of the 20 spans checked per name had samples. The service dashboard's CPU flame graph aggregates the same profiler over time.
> - .NET's HttpClient metrics also count the OTLP exporter's own calls, although its traces suppress them. The service dashboard leaves out port 4317 so that only calls between services remain.
> - The worker's in-process queue adds a service graph edge from WeatherWorker to itself, which Grafana's node graph cannot draw. The service map leaves out `connection_type="messaging_system"`; *Follow a request* shows that hop.
> - Tempo search can drop leading zeros from trace IDs, while Loki keeps all 32 characters, so the log query in *Follow a request* matches `0*` before the selected ID.

[drilldown]: https://grafana.com/docs/grafana/latest/visualizations/simplified-exploration/
[grafana-import]: https://grafana.com/docs/grafana/latest/visualizations/dashboards/build-dashboards/import-dashboards/
[loki-datasource]: https://grafana.com/docs/grafana/latest/datasources/loki/configure/
[loki-otlp]: https://grafana.com/docs/loki/latest/send-data/otel/
[mimir-exemplars]: https://grafana.com/docs/mimir/latest/manage/use-exemplars/store-exemplars/
[otel-lgtm]: https://github.com/grafana/docker-otel-lgtm
[prometheus-datasource]: https://grafana.com/docs/grafana/latest/datasources/prometheus/configure/
[span-profiles]: https://grafana.com/docs/pyroscope/latest/configure-client/trace-span-profiles/dotnet-span-profiles/
[tempo-datasource]: https://grafana.com/docs/grafana/latest/datasources/tempo/configure-tempo-data-source/
[tempo-metrics-generator]: https://grafana.com/docs/tempo/latest/metrics-from-traces/metrics-generator/
[tempo-most-recent]: https://grafana.com/docs/tempo/latest/traceql/construct-traceql-queries/#retrieve-most-recent-results-experimental
[tempo-service-graphs]: https://grafana.com/docs/tempo/latest/metrics-from-traces/service_graphs/
[traceql-metrics]: https://grafana.com/docs/tempo/latest/metrics-from-traces/metrics-queries/configure-traceql-metrics/
[traces-drilldown-access]: https://grafana.com/docs/grafana/latest/visualizations/simplified-exploration/traces/access/
