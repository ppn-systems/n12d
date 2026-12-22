// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Connection;
using Nalix.Dashboard.Application.Logging;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Application.Sampling;
using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Metrics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Recording;
using Nalix.Dashboard.Domain.Reports;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application;

/// <summary>
/// The facade the views bind to: it holds the observed state and coordinates the connection supervisor,
/// the sampling loop, the watch list and the recorder.
/// </summary>
/// <remarks>
/// Each tick sends ONE request whose target mask is the union of what the open views watch, the overview
/// basics, the sections with a limit, and everything while recording. Views subscribe with <see cref="Watch"/> and re-render on
/// <see cref="Changed"/>. Blazor WebAssembly is single-threaded, so state is not locked.
/// </remarks>
public sealed class DashboardStore : IAsyncDisposable
{
    /// <summary>Sections sampled on every tick: the overview and the header read them.</summary>
    public const RuntimeObservationTargets BaseTargets =
        RuntimeObservationTargets.PROCESS | RuntimeObservationTargets.CONNECTIONS | RuntimeObservationTargets.DISPATCH;

    private readonly ISnapshotSource _snapshots;
    private readonly ISettingsStore _settingsStore;
    private readonly ConnectionSupervisor _supervisor;
    private readonly SamplingLoop _loop;
    private readonly SectionWatchList _watchList = new();
    private readonly Dictionary<string, ReportNode> _sections = new(StringComparer.Ordinal);
    private bool _initialized;

    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardStore"/> class.
    /// </summary>
    /// <param name="connection">The connection to the server.</param>
    /// <param name="snapshots">Samples the connected server.</param>
    /// <param name="settingsStore">The browser settings store.</param>
    public DashboardStore(IObservabilityConnection connection, ISnapshotSource snapshots, ISettingsStore settingsStore)
    {
        _snapshots = snapshots;
        _settingsStore = settingsStore;
        _loop = new SamplingLoop(SAMPLE_ONCE);
        _supervisor = new ConnectionSupervisor(connection, Log, ReconnectPolicy.Default);
        _supervisor.Changed += () => NOTIFY(StoreChange.Connection);
        _supervisor.Closed += _loop.Stop;
        _supervisor.Opened += () =>
        {
            SampleCount = 0;
            START_LOOP();
        };
        History = new MetricHistory(Settings.HistorySize);
    }

    /// <summary>Raised after any state change; handlers must marshal to their render context.</summary>
    public event Action<StoreChange>? Changed;

    /// <summary>Gets the connection status.</summary>
    public ConnectionStatus Status => _supervisor.Status;

    /// <summary>Gets the last connection or sampling error.</summary>
    public Notice? Error => _supervisor.Error;

    /// <summary>Gets a value indicating whether an automatic reconnect is in progress.</summary>
    public bool IsReconnecting => _supervisor.IsReconnecting;

    /// <summary>Gets the current preferences.</summary>
    public DashboardSettings Settings { get; private set; } = new();

    /// <summary>Gets the sections that the user's limits need, sampled whichever view is open.</summary>
    private RuntimeObservationTargets RuleTargets
    {
        get
        {
            RuntimeObservationTargets targets = RuntimeObservationTargets.NONE;
            foreach (MetricRule rule in Settings.Rules)
            {
                if (rule.Enabled && Sections.FindByMetric(rule.Metric) is { } section)
                {
                    targets |= section.Target;
                }
            }

            return targets;
        }
    }

    /// <summary>Gets a value indicating whether sampling is paused.</summary>
    public bool IsPaused => _loop.IsPaused;

    /// <summary>Gets the per-metric history.</summary>
    public MetricHistory History { get; private set; }

    /// <summary>Gets the recorder.</summary>
    public MetricRecorder Recorder { get; } = new();

    /// <summary>Gets the dashboard's own event log.</summary>
    public EventLog Log { get; } = new();

    /// <summary>Gets the most recent snapshot.</summary>
    public ObservationSnapshot? Latest { get; private set; }

    /// <summary>Gets the number of successful samples since connecting.</summary>
    public long SampleCount { get; private set; }

    /// <summary>
    /// Gets the latest node of a section, even if the most recent tick did not sample it.
    /// </summary>
    /// <param name="section">The section.</param>
    /// <returns>The node, or <see langword="null"/> when never received.</returns>
    public ReportNode? GetSection(SectionInfo section)
    {
        ArgumentNullException.ThrowIfNull(section);
        return _sections.GetValueOrDefault(section.Key);
    }

    /// <summary>
    /// Loads preferences and reconnects with a stored key, if any. Safe to call more than once.
    /// </summary>
    /// <returns>A task completing when initialized.</returns>
    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        Settings = (await _settingsStore.LoadAsync()).Normalize();
        History = new MetricHistory(Settings.HistorySize);
        NOTIFY(StoreChange.All);

        string? key = await _settingsStore.LoadKeyAsync();
        if (!string.IsNullOrWhiteSpace(key))
        {
            _ = await ConnectAsync(Settings.Endpoint, key, Settings.RememberKey);
        }
    }

    /// <summary>
    /// Connects to <paramref name="endpoint"/> and starts sampling.
    /// </summary>
    /// <param name="endpoint">The server endpoint.</param>
    /// <param name="key">The access key as typed.</param>
    /// <param name="rememberKey">Whether to keep the key across browser restarts.</param>
    /// <returns><see langword="true"/> when connected.</returns>
    public async Task<bool> ConnectAsync(ServerEndpoint endpoint, string key, bool rememberKey)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!AccessKey.TryParse(key, out AccessKey? accessKey))
        {
            _supervisor.Reject(new Notice(NoticeCode.KeyMalformed, AccessKey.HexLength));
            return false;
        }

        Settings = Settings with { Endpoint = endpoint, RememberKey = rememberKey };
        await _settingsStore.SaveAsync(Settings);

        if (!await _supervisor.ConnectAsync(endpoint, accessKey))
        {
            return false;
        }

        await _settingsStore.SaveKeyAsync(accessKey.Hex, rememberKey);
        return true;
    }

    /// <summary>
    /// Disconnects, stops sampling and forgets the in-memory key (a stored key is cleared too).
    /// </summary>
    /// <returns>A task completing when disconnected.</returns>
    public async Task DisconnectAsync()
    {
        await _supervisor.DisconnectAsync();
        await _settingsStore.SaveKeyAsync(null, remember: false);
    }

    /// <summary>Tries to reconnect now instead of waiting for the next attempt.</summary>
    public void RetryNow() => _supervisor.RetryNow();

    /// <summary>
    /// Adds <paramref name="targets"/> to the sampled set until the returned handle is disposed.
    /// </summary>
    /// <param name="targets">The sections a view needs.</param>
    /// <returns>The subscription handle.</returns>
    public IDisposable Watch(RuntimeObservationTargets targets)
    {
        IDisposable handle = _watchList.Add(targets);
        if (Status == ConnectionStatus.Connected && (targets & ~BaseTargets) != 0)
        {
            _ = SAMPLE_ONCE(CancellationToken.None);
        }

        return handle;
    }

    /// <summary>
    /// Pauses or resumes sampling.
    /// </summary>
    /// <param name="paused">Whether to pause.</param>
    public void SetPaused(bool paused)
    {
        _loop.IsPaused = paused;
        Log.Add(LogLevel.Info, new Notice(paused ? NoticeCode.SamplingPaused : NoticeCode.SamplingResumed));
        NOTIFY(StoreChange.Settings);
    }

    /// <summary>
    /// Applies and persists new preferences, restarting the loop when the interval or history size changes.
    /// </summary>
    /// <param name="settings">The new preferences.</param>
    /// <returns>A task completing when applied.</returns>
    public async Task UpdateSettingsAsync(DashboardSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        DashboardSettings previous = Settings;
        Settings = settings.Normalize();
        await _settingsStore.SaveAsync(Settings);

        if (Settings.HistorySize != previous.HistorySize)
        {
            History = new MetricHistory(Settings.HistorySize);
        }

        if (Settings.IntervalMs != previous.IntervalMs && Status == ConnectionStatus.Connected)
        {
            START_LOOP();
        }

        NOTIFY(StoreChange.Settings);
    }

    /// <summary>Replaces the user's limits and stores them with the other preferences.</summary>
    /// <param name="rules">The new rules; unusable ones are dropped.</param>
    /// <returns>A task completing when applied.</returns>
    public Task SetRulesAsync(IReadOnlyList<MetricRule> rules) => UpdateSettingsAsync(Settings with { Rules = rules });

    /// <summary>Starts a recording.</summary>
    public void StartRecording()
    {
        Recorder.Start();
        Log.Add(LogLevel.Info, new Notice(NoticeCode.RecordingStarted));
        NOTIFY(StoreChange.Recording);
    }

    /// <summary>Stops the recording.</summary>
    public void StopRecording()
    {
        Recorder.Stop();
        Log.Add(LogLevel.Info, new Notice(NoticeCode.RecordingStopped, Recorder.RowCount, Recorder.ColumnCount));
        NOTIFY(StoreChange.Recording);
    }

    /// <summary>Clears the metric history.</summary>
    public void ClearHistory()
    {
        History = new MetricHistory(Settings.HistorySize);
        NOTIFY(StoreChange.Samples);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _supervisor.DisposeAsync();
        _loop.Dispose();
    }

    private void START_LOOP() => _loop.Start(TimeSpan.FromMilliseconds(Settings.IntervalMs));

    private async Task SAMPLE_ONCE(CancellationToken ct)
    {
        RuntimeObservationTargets targets = Recorder.IsRecording ? RuntimeObservationTargets.ALL : BaseTargets | _watchList.Targets | RuleTargets;

        ObservationSnapshot snapshot;
        try
        {
            snapshot = await _snapshots.SampleAsync(targets, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _supervisor.ReportFailure(Notice.From(ex));
            return;
        }

        ACCEPT(snapshot);
        _supervisor.ReportSuccess();
        NOTIFY(StoreChange.Samples);
    }

    private void ACCEPT(ObservationSnapshot snapshot)
    {
        Latest = snapshot;
        SampleCount++;
        foreach (ReportNode section in snapshot.Root.Children)
        {
            _sections[section.Name] = section;
        }

        History.Record(snapshot);
        Recorder.Capture(History, snapshot.SampledAt);
    }

    private void NOTIFY(StoreChange change) => Changed?.Invoke(change);
}
