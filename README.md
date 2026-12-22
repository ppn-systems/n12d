# n12d — Nalix Dashboard

[![.NET](https://img.shields.io/badge/.NET-10.0-blueviolet?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![License](https://img.shields.io/github/license/ppn-systems/n12d?style=flat-square)](LICENSE)

A live monitoring dashboard for [Nalix](https://github.com/ppn-systems/nalix) servers, built with Blazor WebAssembly.
It talks to the server over the same encrypted Nalix WebSocket channel the application already uses — no
extra HTTP endpoint, no agent, no metrics database.

- **One request per tick.** The server samples every subsystem the open views need into a single JSON payload
  (compressed by the Nalix frame pipeline), instead of one round-trip per report.
- **Every report, no hand-written parsers.** Reports render generically from their JSON, so new server-side
  fields show up without a dashboard release. Click any number to chart its history.
- **Diagnostics in the browser.** Rolling z-score spike detection and least-squares leak detection (with a
  Student-t p-value) run over the kept history.
- **On a phone too.** Tab bar, touch-readable charts, light and dark. It installs to the home screen, and after the first
  visit it opens from the device, also offline.
- **Recordings.** Capture every metric of every sample and export a wide CSV.
- **No third-party packages.** Only the Blazor WebAssembly runtime and the first-party `Nalix.SDK`. Controls,
  SVG charts, styling and statistics are written in this repository.

## Server setup

Add the [`Nalix.Observability`](https://github.com/ppn-systems/nalix/tree/master/extensions/observability/src/Nalix.Observability)
extension to the server and expose a WebSocket listener:

```csharp
NetworkApplication host = NetworkApplication.CreateBuilder()
    .UseObservability()
    .MapWebSocket<DefaultProtocol>()
        .OnPort(57207)
        .WithPath("/ws/")
        .Bind()
    .Build();
```

On first start the server writes a random 64-character hex access key to `observability.private` in its
configuration directory. That key opens every report and the recorded history (permission `OBSERVER`, nothing else); treat it like a password.

The dashboard is built against Nalix 14.4.5.

## Run the dashboard

```bash
dotnet run --project src/Nalix.Dashboard
```

Open the printed URL, enter host, port, path and the access key. The key is kept in session storage (forgotten
when the browser closes) unless you tick *Remember the key on this device*.

The published build is a static site (`dotnet publish src/Nalix.Dashboard -c Release`); the
[deploy workflow](.github/workflows/deploy.yml) deploys it to Cloudflare Pages.

## Build and test

```bash
dotnet build src/Nalix.Dashboard.slnx -c Release
dotnet run --project tests/Nalix.Dashboard.Tests -c Release
dotnet run --project tests/Nalix.Dashboard.Tests -c Release -- <filter>
```

The test runner is dependency-free and discovers tests by reflection; exit code 0 means every test passed or was skipped.
The optional `<filter>` is a substring of the full test name (`Namespace.Class.Method`).

See [ARCHITECTURE.md](ARCHITECTURE.md) for the project layout and data flow.
