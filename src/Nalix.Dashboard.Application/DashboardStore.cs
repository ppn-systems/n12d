// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Connection;
using Nalix.Dashboard.Application.Diagnostics;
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
    private HashSet<string> _knownKeys = new(StringComparer.Ordinal);
    private ServerList _servers = new();
    private string? _sampledId;
    private int _opening;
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

    /// <summary>Gets the saved servers.</summary>
    public IReadOnlyList<SavedServer> Servers => _servers.Items;

    /// <summary>Gets the server every sample on screen comes from, or the one last used while there is no connection.</summary>
    public SavedServer? Server { get; private set; }

    /// <summary>Gets a value indicating whether one server is being exchanged for another.</summary>
    public bool IsSwitching { get; private set; }

    /// <summary>Gets the server the current or last recording was made on.</summary>
    public SavedServer? RecordedServer { get; private set; }

    /// <summary>Gets a value indicating whether sampling is paused.</summary>
    public bool IsPaused => _loop.IsPaused;

    /// <summary>Gets the per-metric history.</summary>
    public MetricHistory History { get; private set; }

    /// <summary>Gets the latest analysis of the samples; <see cref="RefreshHealth"/> keeps it current.</summary>
    public HealthMonitor Health { get; } = new();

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

        await READ_SERVERS();
        Server = _servers.Find(_servers.CurrentId);
        NOTIFY(StoreChange.All);

        if (Server is { } server && HasKey(server))
        {
            _ = await SwitchAsync(server.Id);
        }
    }

    /// <summary>Gets whether a server can be opened without asking for its access key.</summary>
    /// <param name="server">The server.</param>
    /// <returns><see langword="true"/> when its key is stored.</returns>
    public bool HasKey(SavedServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        return _knownKeys.Contains(server.Id);
    }

    /// <summary>
    /// Connects to <paramref name="endpoint"/> and starts sampling. A server that accepts the key is saved, unless
    /// one with the same address is saved already; that one gets the new key.
    /// </summary>
    /// <param name="endpoint">The server endpoint.</param>
    /// <param name="key">The access key as typed.</param>
    /// <param name="rememberKey">Whether to keep the key across browser restarts.</param>
    /// <param name="name">What to call a server that is not saved yet; blank for its host.</param>
    /// <returns><see langword="true"/> when connected.</returns>
    public async Task<bool> ConnectAsync(ServerEndpoint endpoint, string key, bool rememberKey, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!AccessKey.TryParse(key, out AccessKey? accessKey))
        {
            _supervisor.Reject(new Notice(NoticeCode.KeyMalformed, AccessKey.HexLength));
            return false;
        }

        SavedServer server = (_servers.Find(endpoint) ?? SavedServer.Create(endpoint, name)) with { RememberKey = rememberKey };
        if (!await OPEN(server, accessKey))
        {
            return false;
        }

        // Known at once: the user may switch away before the browser has stored it.
        _ = _knownKeys.Add(server.Id);
        await _settingsStore.SaveKeyAsync(server.Id, accessKey.Hex, rememberKey);
        await EDIT_SERVERS(servers => servers.Put(server) with { CurrentId = server.Id });
        return true;
    }

    /// <summary>
    /// Connects to a saved server with its stored key, leaving the current server.
    /// </summary>
    /// <param name="serverId">The identity of the server.</param>
    /// <returns><see langword="true"/> when connected; <see langword="false"/> as well when its key has to be typed.</returns>
    public async Task<bool> SwitchAsync(string serverId)
    {
        if (_servers.Find(serverId) is not { } server)
        {
            return false;
        }

        if (!AccessKey.TryParse(await _settingsStore.LoadKeyAsync(serverId), out AccessKey? key))
        {
            _ = _knownKeys.Remove(serverId);
            NOTIFY(StoreChange.Connection);
            return false;
        }

        if (!await OPEN(server, key))
        {
            return false;
        }

        await EDIT_SERVERS(servers => servers with { CurrentId = serverId });
        return true;
    }

    /// <summary>Renames a saved server.</summary>
    /// <param name="serverId">The identity of the server.</param>
    /// <param name="name">The name as typed; blank to show the host again.</param>
    /// <returns>A task completing when saved.</returns>
    public Task RenameServerAsync(string serverId, string? name)
        => EDIT_SERVERS(servers => servers.Find(serverId) is { } server ? servers.Put(server.WithName(name)) : servers);

    /// <summary>Forgets a saved server and its key, disconnecting from it first.</summary>
    /// <param name="serverId">The identity of the server.</param>
    /// <returns>A task completing when removed.</returns>
    public async Task RemoveServerAsync(string serverId)
    {
        if (Server?.Id == serverId)
        {
            await CLOSE();
            Server = null;
            RESET(null);
        }

        await _settingsStore.SaveKeyAsync(serverId, null, remember: false);
        await EDIT_SERVERS(servers => servers.Remove(serverId));
    }

    /// <summary>
    /// Disconnects, stops sampling and forgets the key of this server, in memory and stored. Other servers keep theirs.
    /// </summary>
    /// <returns>A task completing when disconnected.</returns>
    public async Task DisconnectAsync()
    {
        string? id = Server?.Id;
        await CLOSE();
        if (id is not null)
        {
            _ = _knownKeys.Remove(id);
            await _settingsStore.SaveKeyAsync(id, null, remember: false);
            NOTIFY(StoreChange.Connection);
        }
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
    /// Brings <see cref="Health"/> up to date if it is more than a few seconds old.
    /// </summary>
    /// <param name="force">Whether to analyse in any case.</param>
    /// <returns><see langword="true"/> when the samples were analysed again.</returns>
    public bool RefreshHealth(bool force = false) => Health.Refresh(History, Settings.Rules, Latest?.SampledAt ?? 0, SampleCount, force);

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
        RecordedServer = Server;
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

    // Opens a connection to one server. Only the latest call may change what is on screen.
    private async Task<bool> OPEN(SavedServer server, AccessKey key)
    {
        int opening = ++_opening;
        IsSwitching = Status == ConnectionStatus.Connected || IsReconnecting || IsSwitching;
        Server = server;
        if (_sampledId != server.Id)
        {
            RESET(server.Id);
        }

        bool opened = await _supervisor.ConnectAsync(server.Endpoint, key);
        if (opening != _opening)
        {
            return false;
        }

        IsSwitching = false;
        NOTIFY(StoreChange.Connection);
        return opened;
    }

    private Task CLOSE()
    {
        _opening++;
        IsSwitching = false;
        return _supervisor.DisconnectAsync();
    }

    // Drops everything the previous server sent. A recording stops, but its rows stay for export.
    private void RESET(string? serverId)
    {
        _sampledId = serverId;
        if (Recorder.IsRecording)
        {
            StopRecording();
        }

        Latest = null;
        SampleCount = 0;
        _sections.Clear();
        History = new MetricHistory(Settings.HistorySize);
        NOTIFY(StoreChange.All);
    }

    private async Task READ_SERVERS()
    {
        ServerList servers = await _settingsStore.LoadServersAsync();
        HashSet<string> known = new(StringComparer.Ordinal);
        foreach (SavedServer server in servers.Items)
        {
            if (AccessKey.TryParse(await _settingsStore.LoadKeyAsync(server.Id), out _))
            {
                _ = known.Add(server.Id);
            }
        }

        _servers = servers;
        _knownKeys = known;
    }

    // Another tab may have changed the list since it was read, so every edit starts from what is stored.
    private async Task EDIT_SERVERS(Func<ServerList, ServerList> edit)
    {
        await _settingsStore.SaveServersAsync(edit(await _settingsStore.LoadServersAsync()));
        await READ_SERVERS();
        Server = _servers.Find(Server?.Id) ?? Server;
        NOTIFY(StoreChange.Connection);
    }

    private async Task SAMPLE_ONCE(CancellationToken ct)
    {
        int opening = _opening;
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
            if (opening != _opening)
            {
                return;
            }

            _supervisor.ReportFailure(Notice.From(ex));
            return;
        }

        // A late answer belongs to the server that was left.
        if (opening != _opening)
        {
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
