<div align="center">

<img src="src/Nalix.Dashboard.Controls/wwwroot/brand/n12d-logo.svg" width="168" alt="N12D" />

# n12d

**See inside your Nalix server, live.**

The dashboard for [Nalix](https://github.com/ppn-systems/nalix) servers. It runs in the browser, installs like an app,
and speaks the encrypted WebSocket your server already has.

**English** · [Tiếng Việt](README.vi.md)

[![.NET 10](https://img.shields.io/badge/.NET-10-512bd4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![Nalix 14.4.5](https://img.shields.io/badge/Nalix-14.4.5-101415?style=flat-square)](https://github.com/ppn-systems/nalix)
[![License](https://img.shields.io/github/license/ppn-systems/n12d?style=flat-square)](LICENSE)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/overview-dark.png" />
  <img src="docs/images/overview.png" alt="Overview: CPU, memory, allocation, connections and traffic over one time axis" />
</picture>

</div>

## What you get

- **Nothing to add but one extension.** No agent, no HTTP endpoint, no metrics database.
- **Every number has a chart.** Click any value in any of the 14 reports to follow it over time. New server fields appear on
  their own.
- **It tells you what is wrong.** Lasting overload, recurring errors and leaks are found in your browser and summed up in one verdict. A passing burst raises no alarm.
- **Your own limits.** Say how high or low a number may go, and for how long, and a breach becomes part of that verdict.
- **It calls you back.** With the dashboard open in the background, a notification tells you about a critical problem or a lost
  connection. No push service involved.
- **Days of history.** Read back what the server recorded, or record a session yourself and export it as CSV.
- **Take the history with you.** Export any metrics and days to Excel, CSV or JSON, sample by sample or averaged.
- **English and Tiếng Việt**, light and dark, switched without losing a sample.

## On your phone

Open the dashboard and choose **Install app**. On an iPhone or iPad: Share, then Add to Home Screen. After the first visit
it opens from the device, even offline; live data still needs the server.

<p align="center">
  <img src="docs/images/phone-overview.png" width="31%" alt="Overview on a phone" />
  <img src="docs/images/phone-network.png" width="31%" alt="Connections on a phone" />
  <img src="docs/images/phone-vi.png" width="31%" alt="Process report in Vietnamese, dark" />
</p>

## Connect your server

Add [`Nalix.Observability`](https://github.com/ppn-systems/nalix/tree/master/extensions/observability/src/Nalix.Observability)
and expose a WebSocket listener:

```csharp
NetworkApplication host = NetworkApplication.CreateBuilder()
    .UseObservability()
    .MapWebSocket<DefaultProtocol>()
        .OnPort(57207)
        .WithPath("/ws/")
        .Bind()
    .Build();
```

On its first start the server writes an access key to `observability.private` in its configuration directory. Enter it with
the host, port and path. The key only opens reports, but treat it like a password.

![Connect screen](docs/images/connect.png)

## Look back

![History: metrics the server recorded, with average and maximum](docs/images/history.png)

## Work on it

[ARCHITECTURE.md](ARCHITECTURE.md) explains how the dashboard is built, tested, translated and deployed. The
[control library](src/Nalix.Dashboard.Controls/README.md) and the [vendored contracts](library/README.md) have their own notes.
