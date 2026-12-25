# Architecture

## Commands

```bash
dotnet run --project src/Nalix.Dashboard                               # run
dotnet test src/Nalix.Dashboard.slnx                                   # test; add --filter <part of a name>
dotnet publish src/Nalix.Dashboard -c Release                          # static site
dotnet test tests/Nalix.Dashboard.E2E.Tests -c Release                 # browser tests of that static site, see below
dotnet run --project tests/Nalix.Dashboard.FakeServer                  # a server with fixed reports to connect to
```

Pull requests and pushes to `master` run `.github/workflows/ci.yml`; see [CI and deployment](#ci-and-deployment).

## Layout

```text
n12d/
├── src/                                   # Nalix.Dashboard.slnx
│   ├── Nalix.Dashboard/                   # Blazor WebAssembly host: Program.cs, App.razor, wwwroot (index.html, css, js, service worker, manifest.json)
│   ├── Nalix.Dashboard.Pages/             # Razor pages and layout (Overview, Section, Metric, History, Diagnostics, Recordings, Log, Settings)
│   ├── Nalix.Dashboard.Controls/          # Design system: tokens.css, ui.css, Ui* components, SVG lanes and line chart, UiFormat
│   ├── Nalix.Dashboard.Application/       # Use cases: DashboardStore facade, connection supervisor, sampling, history explorer, ports
│   ├── Nalix.Dashboard.Transport/         # Adapter: Nalix.SDK WebSocketSession behind the connection, snapshot and history ports
│   ├── Nalix.Dashboard.Infrastructure/    # Adapter: CSV export, browser storage and download
│   └── Nalix.Dashboard.Domain/            # Reports, metrics, history, diagnostics, statistics, recording, notices; no I/O, no UI
├── tests/                                 # xUnit v3, one Nalix.Dashboard.<Project>.Tests per project under src
│   ├── Nalix.Dashboard.TestKit/           # What several test projects share
│   ├── Nalix.Dashboard.E2E.Tests/         # Browser tests of the published site; not in the solution
│   └── Nalix.Dashboard.FakeServer/        # The Nalix server they connect to; not in the solution
├── docs/images/                           # Screenshots of the README
├── library/                               # Vendored Nalix.Observability.Contracts.dll (not on NuGet)
└── Directory.Build.props · Directory.Packages.props · Version.props · global.json
```

Dependencies point inward (checked by `LayeringTests` in `Application.Tests` and `Pages.Tests`):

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
| `IHistoryDocuments` (`IHistoryDocument`) | `HistoryDocuments` (Excel, CSV, JSON) |
| `ISettingsStore`, `IFileSaver` (`IFileDraft`) | `BrowserSettingsStore`, `BrowserFileSaver` |
| `INotificationCenter` | `BrowserNotificationCenter` |

`DashboardStore` is a facade. The work is in `ConnectionSupervisor` (status, reconnect), `SamplingLoop` (timer),
`SectionWatchList` (which sections the open views need), `SampleArchive` (what the server has sent), `ServerDirectory` (the
saved servers and their keys) and `MetricRecorder`. Two use cases read the store from outside:
`HealthMonitor` (one shared analysis of the samples, on demand and at most every 5 s; with a long history less often, so that it
takes no more than about 2 % of the time) and `AlertWatcher` (notifications).

## Data flow

1. `SamplingLoop` runs one `PeriodicTimer`. Each tick `DashboardStore` builds a target mask: the overview basics
   (`PROCESS | CONNECTIONS | DISPATCH`), plus whatever the open views registered with `Watch(...)` and the user's
   limits need, or `ALL` while recording.
2. `NalixSnapshotSource` sends one encrypted `RuntimeObservation` request. The server
   (`Nalix.Observability`) writes every requested section into one JSON object and replies; the Nalix frame
   pipeline compresses it when worthwhile.
3. `ReportJsonReader` parses the payload into an immutable `ReportNode` tree, decoding property names on the
   stack and reusing cached strings, since the same names arrive every tick.
4. `MetricHistory` appends the numeric leaves to fixed-size ring buffers keyed by path (`MetricSeriesSet`)
   (`Dispatch.MiddlewareMetrics[Auth].TotalExecutions`) and derives rates from cumulative counters
   (CPU %, allocation rate, GC/s) through `ProcessRates`; GC/s is that of generation 0, which counts every collection.
   Every other counter named in `Counters` gets its growth from `MetricHistory.Rate(path)`, a `CounterRate` worked out when
   a view first asks for it; a total that goes backwards, a restart or a server clock set back starts the rate afresh. `MetricHistory.Change(path)` adds up what a
   counter gained over the kept samples. `ServerRestarts` notes a restart as it is recorded: `Process.UptimeMs` is shorter
   than the time since the previous sample. Across a restart the new total is what was counted; otherwise the increase is,
   and a fall counts as nothing. `Clocks` lists the uptimes and times of day, which are shown as they are and never analysed.

   Lists of more than 32 items are not kept, except the items somebody opened (`Follow`, the last 16) or set a limit on
   (`Require`). Values outside lists and items of lists have separate limits, so a server with a thousand object pools leaves
   room for every other section. `MetricRecorder` reads long lists from the report itself, up to 4,096 columns, and counts
   what it left out.
   **Current.** A series keeps the last number there was; what stands for the present is `MetricHistory.Current(path)`
   (`CounterRate.IsCurrent` for a rate): the value came with the latest answer for its section, or, without a section, with
   the latest sample. A section that was asked for and did not come is forgotten and its values read a dash; one that was
   not asked for keeps them. A lane ends now, so the line of a value that has stopped ends at its last number.
5. `DashboardStore.Changed` says what changed (`StoreChange`), and each view re-renders only for the kinds in its
   `RenderOn`: a sample never re-renders the shell. Views draw a report of more than 8 KB after the browser task that read
   it (`DrawQueue`), and one that takes over 20 ms ends the turn, so scrolling and typing come in between. Charts draw at most 240 points per line, keeping
   each bucket's minimum and maximum so spikes survive. A line breaks where samples are missing, and the pointer reads a dash there.

## Diagnostics and limits

`DiagnosticsAnalyzer` runs over the kept samples when a view or the notifications ask `HealthMonitor` for it (every 5 s at
most, never per sample, one result for all) and returns `DiagnosticFinding`s: spikes, trends, and breaches of the user's limits.

**What is found without being asked.** `MetricWatch` lists the watched metrics with every limit, and nothing else decides a
severity.

- Severity follows impact and duration: a value must be high in absolute terms and stay there (`LoadDetector`), errors or
  drops must recur (`RecurrenceDetector`), and memory, threads or a queue must climb for minutes (`TrendDetector`). How
  unusual a value is never decides by itself; bursts of allocation, traffic, GC or connections are `Info`, and so is memory
  climbing in the first five minutes of a server.
- Lasting load is told as measured (`LastingLoad`). A window begins and ends at a sample at or above the limit and is the
  shortest one that is long enough; four in five of its samples are at or above the limit. Windows that overlap or touch are
  a stretch. The duration is that of the stretches added up, not the time between them, and the value is the mean of every
  sample in them, dips included.
- Time in which nothing was measured is not load. `SamplingPace` alone says what a pause in sampling is, for this and for
  the user's limits: a step longer than 3 s and than three usual steps. NaN samples say nothing.
- A metric has one finding per incident; repeats within two minutes are folded, and all bursts of a metric are one row with
  their number and peak. `At` is when it was last seen and `Since` when it began, as far as the kept samples show; both can
  move, so neither identifies an incident.
- `HealthVerdict` counts what was seen in the last two minutes. Diagnostics lists the rest as earlier.
- `DiagnosticsAnalyzerTests` runs a simulated server: calm must be healthy for 100 seeds, and each kind of trouble must be
  found in time. A new watch has to pass both.
- `Remarkable` marks values worth a look, such as an unhealthy pool or a pipeline that takes seconds. A mark is not a finding.

**The user's limits.** A limit is a `MetricRule` in `DashboardSettings`: metric, above or below, value, hold, severity, on or
off. There are none by default. When it is breached together with an automatic finding of the same metric that is no graver,
only the limit is reported. A breach that ended is past for the verdict and hides nothing.

- `LimitDetector` keeps no state; it reads the breach off the history, so a new rule applies to samples already kept, and
  switching servers, which drops the samples, starts every hold again. The rules are the same for every server.
- **Starting is strict**: every sample of the hold must be past the limit, two at least. **Ending is lenient**: it takes three
  samples in a row within the limit. NaN and missing samples do neither; a pause in sampling ends the run.
- **The sentence does not claim more than was seen.** "Above the limit for the last 5 min" and a present value are only said
  if every sample since the breach began was past the limit. Otherwise it went on and off, and the worst value is given.
  For an ended breach only the samples from its first to its last breaching one count.
- A rule has at most one finding, dated to its latest breaching sample. An ended breach is reported for five more minutes,
  in the past tense (`WasAboveLimit`, `WasAboveLimitOnAndOff`).
- The section of an enabled rule is sampled on every tick, whichever view is open.
- `MetricRulesJsonConverter` skips stored rules it cannot read, one by one, so that a rule from another version never costs
  the other settings. `MetricRule.Clean` drops invalid ones and keeps 20 at most, one per
  `Identity`: a rule on and the same rule off are one rule, and `Put` lets the one just added or edited win.
- `UiUnit` reads what people type (`1.5 GiB`, `1,5`, `500 ms`) in the units `UiFormat.Auto` writes.

## Export of history

The domain decides what to read (`HistoryExportPeriod`, `HistoryExportPlan`, `HistoryPieces`), joins the pieces
(`HistoryRowJoiner`) and sums them up (`HistorySummarizer`). In the application, `HistoryExportForm` turns choices into a request
and its plan, `HistoryExporter` copies the history, and `HistoryExportJob` follows one export. `HistoryExportDialog` only
switches between the components that show them: choices, progress and result.

- **Limits of the server.** One answer holds 32 metrics, 2000 buckets and `MaxPayloadBytes`, and the server widens the
  buckets when they do not fit. `HistoryPayload` repeats that sum, `HistoryPieces` cuts the metrics and the time so that it
  never happens, and `HistoryBlockReader` checks the step of every answer. A smaller `MaxPayloadBytes` is found out that way,
  and the pieces shrink.
- **One request at a time**, each followed by a pause of half its round trip. The connection answers requests in turn, so a
  live sample waits for one piece at most.
- **Average and maximum are all the server sends** per bucket. "Every sample" therefore asks for buckets as wide as the
  recording interval, centred on the day's first sample; a time can be half an interval off. Two samples in one bucket show up
  as an average below the maximum, and the piece is read again at half the width.
- **Averages** come from the server on a grid aligned to the local clock; empty buckets stay as empty cells. A true minimum
  needs every sample, so it is a choice. Without it the summary says "lowest average" and "P95 of averages".
- **Memory.** Rows leave .NET in pieces of 256 KiB as parts of one `Blob` (`js/file-draft.js`). The summary keeps the highest
  5 % of each metric's values for an exact P95.
- **All or nothing.** The file is saved after the last piece. Cancelling, losing the connection, switching the server and
  leaving the page drop the parts.
- **Excel** is a workbook written by hand (`ZipArchive`), because Excel reads a CSV by the regional settings: with a decimal
  comma, `12.5` becomes a date or a text. Text cells of a CSV that start like a formula are quoted with `'`.

## Several servers

`DashboardStore` has one connection and holds the samples of one server, `Store.Server`. `ServerList` is the saved ones, and
`ServerForm` what is typed on the connect screen.

- **Identity.** A server is saved once it has accepted a key. Connecting to an address that is saved already updates that
  entry; any other address adds one. The name is optional and the id never changes.
- **Switching** (`SwitchAsync`) sets the new server, drops every sample, stops a recording and only then connects. Its rows
  stay for export under `RecordedServer`. Answers still on their way from the server that was left are ignored, and
  `MainLayout` closes the page while `IsSwitching`, so no page carries over what it had read.
- **Storage.** `n12d.servers` (local storage) has the list, `n12d.server` (session storage) the server of this tab, and
  `n12d.key.<id>` the key of one server: in session storage, or in local storage if the user asked to remember it. Keys are
  never part of the JSON. Every edit reads the stored list first, because another tab may have changed it.
- **Upgrade.** `BrowserSettingsStore` turns the single endpoint in `n12d.settings` and `n12d.key` into the first saved server.
- With one server the connect screen is just the form, and the menu only offers to add another.

## User interface

- **Shell** (`Pages/Layout`): a grid exactly as tall as the screen whose only scroller is `.nx-main`. `NavModel` has
  five areas; `AreaTabs` is one element that is a tab bar at the bottom of a phone and a row in the header above
  860 px, and `PageStrip` lists the pages of the current area.
- **Measurements** (`Controls/UiLanes`, `Pages/Shared/MetricLanes`): one lane per measurement over a shared time axis.
  Pointing, touching or using the arrow keys reads every lane at that moment. `js/plot.js` moves the guide line;
  .NET only supplies the values.
- **Tables** (`Controls/UiTable`, `Controls/Tables`): `UiTableModel` decides which rows are drawn, `UiTableOrder`
  searches, sorts and holds them, and `UiTableMeasure` finds the columns and their widths, all without any UI. Above 50 rows only those near the view are drawn, between two spacer rows, so rows have one fixed height
  and columns a width that only grows. A row draws itself again only if a value changed. While the list is scrolled or a cell
  has the focus, a sample changes values but not the order. `js/table.js` reports the scroll position and has the one click handler.
  Columns are as wide as `UiTableMeasure` finds their content; the one with the longest text gives way when room is short.
- **Dialogs** (`Controls/UiDialog`) are the native `<dialog>`: the browser holds the focus and gives it back. The page decides
  when one closes, so Escape only asks. On a phone it is a sheet at the bottom.
- **Names of metrics** come from `MetricNames`; the path stands beside a name wherever it is needed to find the metric elsewhere.
- **Connect screen** (`SignalField`): five looping traces that swing wider while connecting and go flat after a failure.
  Only transforms are animated, and nothing moves under `prefers-reduced-motion`.
- **Cost.** `UiTracer` writes integer SVG coordinates by hand, because number formatting dominated a tick in the WASM
  interpreter. Lines are `path` data with one `M` per unbroken run. Keep `string.Format`, `ToString("…")` and per-point allocations out of anything drawn per sample.
- **Colour.** The interface is ink on grey; saturated colours are data (`--chart-*`) or state. The dark values stand
  twice in `tokens.css`, once for the OS preference and once for the explicit theme.

## Languages

English is the default, Vietnamese the second language. As in AtmosOS, each assembly has a marker class `Resources/Language`
with `Language.resx` and `Language.vi.resx`, and components read `L["Key"]` from an `IStringLocalizer<Language>`.

- Both languages are embedded in the main assembly, because the app runs with invariant globalization and switches without
  a reload: `MainLayout` rebuilds the shell under a new key while the store keeps every sample. Numbers and dates look the
  same in both.
- Domain, application and transport contain no sentences. They return a `Notice` (a `NoticeCode` and its values), and
  `NoticeText` puts it into words: `NoticeCode.Spike` is the text `Notice_Spike`. Texts for sections, lanes, severities and log
  levels are found by name in the same way.
- Server fields go through `FieldNames`: `Fields.vi.resx` where it has the name, otherwise the English words of the name itself.
- To add a language, add it to `UiLanguage.Supported`, add its `.xx.resx` files and list them in the two project files.
  `LocalizationTests` fails on a missing key or a different placeholder.

## Notifications

Off by default (`DashboardSettings.Notifications`). They are local notifications of the browser: there is no push service, so the
page has to stay open.

- `AlertWatcher` (`Application/Alerts`) follows the store on every page and raises an `Alert` while the page is hidden. What happens
  while it is visible counts as seen. It asks `Domain/Alerts` for every decision; the numbers are in `AlertPolicy`.
- `IncidentTracker` decides which findings are news: critical ones of any `FindingKind` that were seen since the last analysis.
  That they last is up to the analysis. A limit that is no longer breached is never news. A metric is one incident until it was
  quiet for 10 minutes; `Since` cannot tell, because it moves on when the start of a long incident leaves the kept history.
- `AttentionBudget` allows 4 loud notifications an hour for findings, and 4 for the connection; what is held back joins the next
  one. Further metrics within a minute join without a sound.
- `SettlingPeriod`: what is seen in the first 30 samples after connecting or switching servers, or after a gap of more than 90 s,
  is passed over. What still goes on afterwards is told then.
- `LossTracker`: a lost connection is told after 30 s, with the next attempt to reconnect. Slow answers are no loss; it
  takes a closed socket or three failed samples in a row.
- `AlertNotifier` (`Pages/Layout`) and `AlertText` put the alert into words. A server has one notification for findings and one
  for its connection, replaced by `tag`. All go away when the page is visible.
- `js/notifications.js` asks for permission and hands the notification to the service worker, since Android has no
  `new Notification`. Both workers import `js/notification-click.js`: a click brings back the tab that sent it and moves there
  without a reload, or opens a new one.

Hidden pages: Chromium 159 lets a chained timer of a page fire once a minute after 5 minutes in the background. Sampling and
reconnecting are not affected, because their timers start from network events: 60 samples a minute over 8 hidden minutes,
a lost connection told after about 35 s (with that grace period cut to 10 s for the test). Keep it that way: do not add a timer that restarts itself. What cannot
be avoided is a frozen page: phones, sleeping computers and the energy savers of browsers stop it completely, and it goes on when
woken. Firefox, Safari and real phones have not been measured.

## Installing, offline and updates

`manifest.json` makes the dashboard installable. `js/install.js` catches the browser's prompt before Blazor starts, and
`InstallApp` offers it, or shows the steps where the browser has no prompt (Safari).


`dotnet publish` swaps `wwwroot/service-worker.js` (development, caches nothing) for `service-worker.published.js` and
writes `service-worker-assets.js`, the list of every file with its SHA-256.

1. The first visit downloads the app while the splash shows Blazor's own percentage. After `load` the worker stores
   the whole build in Cache Storage, all or nothing.
2. Later visits are answered from that cache, so nothing is downloaded and the app opens without a network. Live data
   still needs the server.
3. `js/app-update.js` checks for a new version on return to the tab and every hour. Unchanged files are copied from the
   old cache. If the dashboard is open, `UpdateNotice` asks before reloading, since a reload drops the kept samples;
   otherwise the new version takes over at once.

The Vietnamese font is not part of the first download; it is stored once a page asks for it.

`_headers` keeps the worker, its asset list and `index.html` out of HTTP caches. Files may be removed from the bundle
after publish only if the worker excludes them (`.br`, `.gz`); changing one breaks its hash and the install, except
`index.html`, which is not hash-checked.

On a dropped connection or three consecutive failed samples `ConnectionSupervisor` reconnects with exponential backoff
(1 s → 30 s) using the in-memory key. The banner's button, a return to the tab or a returning network skip the wait.

## Protocol

| Opcode | Packet | Permission |
| :--- | :--- | :--- |
| `0x00FF` | `ObservabilityAccess` — presents the 32-byte key, grants `OBSERVER` | `NONE` |
| `0x00FE` | `RuntimeObservation` — `Targets` mask in, one JSON object keyed by section out | `OBSERVER` (exact match) |

The contracts live in `nalix/extensions/observability/src/Nalix.Observability.Contracts`; refresh `library/` after a change
(see `library/README.md`).

## Browser tests

`tests/Nalix.Dashboard.E2E.Tests` drives Chromium through Playwright against the **published** site, since the trimmed
build and its service worker are what users get. It is not in `Nalix.Dashboard.slnx`, so testing the solution (and the
unit tests of CI) needs no browser and gets no slower.

```bash
dotnet publish src/Nalix.Dashboard -c Release                          # again after every change under src
dotnet build tests/Nalix.Dashboard.E2E.Tests -c Release
pwsh artifacts/bin/Nalix.Dashboard.E2E.Tests/release/playwright.ps1 install chromium --no-shell   # once per Playwright version
dotnet test tests/Nalix.Dashboard.E2E.Tests -c Release                 # add --filter <part of a name>
```

| Variable | Meaning |
| :--- | :--- |
| `N12D_E2E_CHROMIUM` | Path of a Chromium to use; `playwright install` is then not needed |
| `N12D_E2E_SITE` | Another `wwwroot` to test |
| `N12D_E2E_TRACE=1` | Also keep a Playwright trace of failed tests; slower. In CI: re-run the job with debug logging |

- `SiteServer` serves the site like Cloudflare Pages, without its `_headers`: unknown paths get `index.html`. It can also stop, or publish a
  next version, for the offline and update tests.
- `Nalix.Dashboard.FakeServer` hosts `Nalix.Hosting` with the two opcodes above and answers from `reports.json`, in a process
  of its own so that a test can kill it. The key is generated for each run; `N12D_FAKE_CONNECTIONS` tells two servers apart,
  `N12D_FAKE_WITHOUT` leaves fields out, and `N12D_FAKE_VALUES` sends others than those of the file, `null` included. `Nalix.Hosting` must have the version of `Nalix.SDK`.
- Every page of `NavModel` is opened at 360 and 1440 px in both languages; a new page is covered without a new test.
- Wait for a condition, never for a time, and find elements by role, label or id. `DashboardPage` is the one place that knows
  the connect form and the header.
- A failed test leaves a screenshot and its console errors in `artifacts/e2e`; CI uploads them.

## CI and deployment

`ci.yml` first asks `.github/scripts/changes.sh` what changed, and skips the rest when nothing needs it:

| Changed | Tests | Deployment |
| :--- | :---: | :---: |
| `src/`, the vendored assembly, versions and build settings | yes | yes |
| `tests/`, CI itself | yes | no |
| Documents (`*.md`, `docs/`) and anything else | no | no |

- A new kind of file that ends up on the site has to be added to that script.
- The unit tests and the browser tests run side by side. The deployment waits for both and uploads the very files the
  browser tests ran against, then checks that Cloudflare Pages serves them.
- `master` goes to https://n12d.pages.dev and a pull request to a preview of its own.
- A push to `master` is compared with the last run on `master` that went through, not with the commit before. After a failed
  run the next one therefore still deploys what is missing, even when it only changes a document.
- To deploy without a change: *Actions › CI › Run workflow*.
- Secrets: `CLOUDFLARE_API_TOKEN` and `CLOUDFLARE_ACCOUNT_ID`. Pull requests of forks and Dependabot cannot read them and get
  no preview.

## Conventions

- C# preview on .NET 10, nullable enabled, warnings are errors, code style enforced in build (`.editorconfig`).
- No third-party packages: `Directory.Packages.props` lists everything the dashboard ships. xUnit, Playwright and `Nalix.Hosting` are for tests only.
- Hot paths (parsing, history) avoid LINQ and per-sample allocations where it is cheap to do so.
- Release publish strips symbols and XML docs from the downloadable output.
