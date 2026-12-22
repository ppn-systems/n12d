# Architecture

## Layout

```text
n12d/
├── src/                                   # Nalix.Dashboard.slnx
│   ├── Nalix.Dashboard/                   # Blazor WebAssembly host: Program.cs, App.razor, wwwroot (index.html, css, js, service worker, manifest)
│   ├── Nalix.Dashboard.Pages/             # Razor pages and layout (Overview, Section, Metric, History, Diagnostics, Recordings, Log, Settings)
│   ├── Nalix.Dashboard.Controls/          # Design system: tokens.css, ui.css, Ui* components, SVG lanes and line chart, UiFormat
│   ├── Nalix.Dashboard.Application/       # Use cases: DashboardStore facade, connection supervisor, sampling, history explorer, ports
│   ├── Nalix.Dashboard.Transport/         # Adapter: Nalix.SDK WebSocketSession behind the connection, snapshot and history ports
│   ├── Nalix.Dashboard.Infrastructure/    # Adapter: CSV export, browser storage and download
│   └── Nalix.Dashboard.Domain/            # Reports, metrics, history, diagnostics, statistics, recording; no I/O, no UI
├── tests/Nalix.Dashboard.Tests/           # Dependency-free test runner (dotnet run)
├── library/                               # Vendored Nalix.Observability.Contracts.dll (not on NuGet)
└── Directory.Build.props · Directory.Packages.props · Version.props · global.json
```

Dependencies point inward (`LayeringTests` checks the two inner layers):

```text
Nalix.Dashboard (host, composition root)
 ├── Pages ───────────► Controls ──► Domain
 │     └──────────────► Application ──► Domain
 ├── Transport ───────► Application
 └── Infrastructure ──► Application
```

`Domain` references only the Nalix contracts, which are its shared kernel with the server. `Application` owns the
ports; the host's `Program.cs` is the only place that names their adapters:

| Port | Adapter |
| :--- | :--- |
| `IObservabilityConnection` | `NalixObservabilityConnection` |
| `ISnapshotSource` | `NalixSnapshotSource` |
| `IHistoryReader` | `NalixHistoryReader` |
| `IRecordingExporter` | `CsvRecordingExporter` |
| `ISettingsStore`, `IFileSaver` | `BrowserSettingsStore`, `BrowserFileSaver` |

`DashboardStore` is a facade. The work is in `ConnectionSupervisor` (status, reconnect), `SamplingLoop` (timer),
`SectionWatchList` (which sections the open views need) and `MetricRecorder`.

## Data flow

1. `SamplingLoop` runs one `PeriodicTimer`. Each tick `DashboardStore` builds a target mask: the overview basics
   (`PROCESS | CONNECTIONS | DISPATCH`), plus whatever the open views registered with `Watch(...)`, or `ALL`
   while recording.
2. `NalixSnapshotSource` sends one encrypted `RuntimeObservation` request. The server
   (`Nalix.Observability`) writes every requested section into one JSON object and replies; the Nalix frame
   pipeline compresses it when worthwhile.
3. `ReportJsonReader` parses the payload into an immutable `ReportNode` tree, decoding property names on the
   stack and reusing cached strings, since the same names arrive every tick.
4. `MetricHistory` appends every numeric leaf to a fixed-size ring buffer keyed by path
   (`Dispatch.MiddlewareMetrics[Auth].TotalExecutions`) and derives rates from cumulative counters
   (CPU %, allocation rate, GC/s) through `ProcessRates`.
5. `DashboardStore.Changed` says what changed (`StoreChange`), and each view re-renders only for the kinds in its
   `RenderOn`: a sample never re-renders the shell. Charts draw at most 240 points per line, keeping each bucket's
   minimum and maximum so spikes survive.

## User interface

- **Shell** (`Pages/Layout`): a grid exactly as tall as the screen whose only scroller is `.nx-main`. `NavModel` has
  five areas; `AreaTabs` is one element that is a tab bar at the bottom of a phone and a row in the header above
  860 px, and `PageStrip` lists the pages of the current area.
- **Measurements** (`Controls/UiLanes`, `Pages/Shared/MetricLanes`): one lane per measurement over a shared time axis.
  Pointing, touching or using the arrow keys reads every lane at that moment. `js/plot.js` moves the guide line;
  .NET only supplies the values.
- **Cost.** `UiTracer` writes integer SVG coordinates by hand, because number formatting dominated a tick in the WASM
  interpreter. Keep `string.Format`, `ToString("…")` and per-point allocations out of anything drawn per sample.
- **Colour.** The interface is ink on grey; saturated colours are data (`--chart-*`) or state. The dark values stand
  twice in `tokens.css`, once for the OS preference and once for the explicit theme.

## Offline and updates

`dotnet publish` swaps `wwwroot/service-worker.js` (development, caches nothing) for `service-worker.published.js` and
writes `service-worker-assets.js`, the list of every file with its SHA-256.

1. The first visit downloads the app while the splash shows Blazor's own percentage. After `load` the worker stores
   the whole build in Cache Storage, all or nothing.
2. Later visits are answered from that cache, so nothing is downloaded and the app opens without a network. Live data
   still needs the server.
3. `js/app-update.js` checks for a new version on return to the tab and every hour. Unchanged files are copied from the
   old cache. If the dashboard is open, `UpdateNotice` asks before reloading, since a reload drops the kept samples;
   otherwise the new version takes over at once.

`_headers` keeps the worker, its asset list and `index.html` out of HTTP caches. Files may be removed from the bundle
after publish only if the worker excludes them (`.br`, `.gz`); changing one breaks its hash and the install, except
`index.html`, which is not hash-checked.

On a dropped connection or three consecutive failed samples `ConnectionSupervisor` reconnects with exponential backoff
(1 s → 30 s) using the in-memory key.

## Protocol

| Opcode | Packet | Permission |
| :--- | :--- | :--- |
| `0x00FF` | `ObservabilityAccess` — presents the 32-byte key, grants `OBSERVER` | `NONE` |
| `0x00FE` | `RuntimeObservation` — `Targets` mask in, one JSON object keyed by section out | `OBSERVER` (exact match) |

The contracts live in `nalix/extensions/observability/src/Nalix.Observability.Contracts`; refresh `library/` after a change
(see `library/README.md`).

## Conventions

- C# preview on .NET 10, nullable enabled, warnings are errors, code style enforced in build (`.editorconfig`).
- No third-party packages: `Directory.Packages.props` lists the whole dependency surface.
- Hot paths (parsing, history) avoid LINQ and per-sample allocations where it is cheap to do so.
- Release publish strips symbols and XML docs from the downloadable output.
