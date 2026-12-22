// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.Localization;
using Nalix.Dashboard;
using Nalix.Dashboard.Application;
using Nalix.Dashboard.Application.Alerts;
using Nalix.Dashboard.Application.Diagnostics;
using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Controls.Localization;
using Nalix.Dashboard.Domain.Alerts;
using Nalix.Dashboard.Infrastructure.Browser;
using Nalix.Dashboard.Infrastructure.Export;
using Nalix.Dashboard.Pages.Shared;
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
_ = builder.Services.AddSingleton<IHistoryDocuments, HistoryDocuments>();
_ = builder.Services.AddSingleton<ISettingsStore, BrowserSettingsStore>();
_ = builder.Services.AddSingleton<IFileSaver, BrowserFileSaver>();
_ = builder.Services.AddSingleton<INotificationCenter, BrowserNotificationCenter>();
_ = builder.Services.AddSingleton<DashboardStore>();
_ = builder.Services.AddSingleton<HealthMonitor>();
_ = builder.Services.AddSingleton(static s => new AlertWatcher(
    s.GetRequiredService<DashboardStore>(), s.GetRequiredService<HealthMonitor>(), s.GetRequiredService<INotificationCenter>(), AlertPolicy.Default, TimeProvider.System));
_ = builder.Services.AddSingleton(static s => new HistoryExporter(
    s.GetRequiredService<IHistoryReader>(), s.GetRequiredService<IHistoryDocuments>(), s.GetRequiredService<IFileSaver>()));

// One language for the whole app; every text comes from the resx files beside the components.
_ = builder.Services.AddSingleton<UiLanguage>();
_ = builder.Services.AddSingleton<FieldNames>();
_ = builder.Services.AddSingleton<MetricNames>();
_ = builder.Services.AddSingleton<HistoryFileDescription>();
_ = builder.Services.AddSingleton(typeof(IStringLocalizer<>), typeof(ResxStringLocalizer<>));

WebAssemblyHost host = builder.Build();

// Before the first render, so that the connect screen does not flash in English.
DashboardSettings settings = await host.Services.GetRequiredService<ISettingsStore>().LoadAsync();
_ = host.Services.GetRequiredService<UiLanguage>().Set(settings.Language);

await host.RunAsync();
