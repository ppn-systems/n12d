// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Nalix.Dashboard;
using Nalix.Dashboard.Application;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Infrastructure.Browser;
using Nalix.Dashboard.Infrastructure.Export;
using Nalix.Dashboard.Transport;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Composition root: the only place that knows which adapter implements which port.
_ = builder.Services.AddSingleton<NalixObservabilityConnection>();
_ = builder.Services.AddSingleton<IObservabilityConnection>(static s => s.GetRequiredService<NalixObservabilityConnection>());
_ = builder.Services.AddSingleton<ISnapshotSource, NalixSnapshotSource>();
_ = builder.Services.AddSingleton<IHistoryReader, NalixHistoryReader>();
_ = builder.Services.AddSingleton<IRecordingExporter, CsvRecordingExporter>();
_ = builder.Services.AddSingleton<ISettingsStore, BrowserSettingsStore>();
_ = builder.Services.AddSingleton<IFileSaver, BrowserFileSaver>();
_ = builder.Services.AddSingleton<DashboardStore>();

await builder.Build().RunAsync();
