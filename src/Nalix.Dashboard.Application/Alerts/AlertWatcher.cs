// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Diagnostics;

namespace Nalix.Dashboard.Application.Alerts;

/// <summary>
/// Watches the server for a user who turned notifications on, whatever page is open, and raises an alert when there is news
/// while the dashboard is hidden.
/// </summary>
/// <remarks>
/// What happens while the dashboard is visible counts as seen. The watcher has no timer of its own, which a browser
/// would slow down in a hidden page: it runs on every sample and on every attempt to reconnect.
/// </remarks>
public sealed class AlertWatcher : IDisposable
{
    private readonly DashboardStore _store;
    private readonly INotificationCenter _center;
    private readonly AlertPolicy _policy;
    private readonly TimeProvider _time;
    private readonly IncidentTracker _incidents;
    private readonly List<DiagnosticFinding> _unseen = [];
    private bool _active;
    private string? _serverId;
    private bool _wasHidden;
    private long _analyzedAt;
    private long _sampledAt;
    private long _samples;
    private long _settledAt;
    private DateTimeOffset? _lostSince;
    private bool _lossSettled;
    private bool _lossAnnounced;
    private DateTimeOffset _lossAttentionAt;
    private DateTimeOffset _findingsAttentionAt;

    /// <summary>
    /// Initializes a new instance of the <see cref="AlertWatcher"/> class.
    /// </summary>
    /// <param name="store">The observed state.</param>
    /// <param name="center">The browser's notifications.</param>
    /// <param name="policy">When something is worth a notification.</param>
    /// <param name="time">The clock.</param>
    public AlertWatcher(DashboardStore store, INotificationCenter center, AlertPolicy policy, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(center);
        ArgumentNullException.ThrowIfNull(policy);
        _store = store;
        _center = center;
        _policy = policy;
        _time = time;
        _incidents = new IncidentTracker(policy.CoolDown);
        _store.Changed += ON_STORE;
        _center.Changed += ON_CENTER;
        SYNC();
    }

    /// <summary>Raised when the user should be told something.</summary>
    public event Action<Alert>? Raised;

    /// <summary>Gets a value indicating whether alerts are wanted and the browser allows them.</summary>
    public bool IsActive => _store.Settings.Notifications && _center.Access == NotificationAccess.Granted;

    /// <inheritdoc/>
    public void Dispose()
    {
        _store.Changed -= ON_STORE;
        _center.Changed -= ON_CENTER;
    }

    private void ON_STORE(StoreChange change)
    {
        if ((change & StoreChange.Settings) != 0)
        {
            SYNC();
        }

        if (!_active)
        {
            return;
        }

        if (_store.Server?.Id != _serverId)
        {
            RESTART();
        }

        if ((change & StoreChange.Connection) != 0)
        {
            CHECK_CONNECTION();
        }

        if ((change & StoreChange.Samples) != 0)
        {
            CHECK_FINDINGS();
        }
    }

    private void ON_CENTER()
    {
        SYNC();
        if (_center.IsHidden == _wasHidden)
        {
            return;
        }

        _wasHidden = _center.IsHidden;
        _unseen.Clear();
        _findingsAttentionAt = default;

        // A banner told whoever was looking; the same loss is not news once they leave.
        _lossSettled |= _lostSince is { } since && _time.GetUtcNow() - since >= _policy.LostAfter;
        _lossAnnounced = false;
    }

    private void SYNC()
    {
        bool active = IsActive;
        if (active == _active)
        {
            return;
        }

        _active = active;
        _wasHidden = _center.IsHidden;
        RESTART();
        if (active)
        {
            CHECK_CONNECTION();
            CHECK_FINDINGS();   // learns what is old already
        }
    }

    // What was known belongs to the server that was watched.
    private void RESTART()
    {
        _serverId = _store.Server?.Id;
        _incidents.Reset();
        _unseen.Clear();
        _lostSince = null;
        _lossSettled = false;
        _lossAnnounced = false;
        _analyzedAt = 0;
        _samples = _store.SampleCount;
        _sampledAt = _store.Latest?.SampledAt ?? 0;
        _settledAt = _policy.SettlingSamples;
    }

    private void CHECK_FINDINGS()
    {
        if (_store.Latest is not { } latest || _store.Server is not { } server)
        {
            return;
        }

        if (_store.SampleCount < _samples)
        {
            _settledAt = _policy.SettlingSamples;
        }
        else if (latest.SampledAt - _sampledAt > Math.Max(_policy.Gap.TotalMilliseconds, 3.0 * _store.Settings.IntervalMs))
        {
            _settledAt = _store.SampleCount + _policy.SettlingSamples;
        }

        _samples = _store.SampleCount;
        _sampledAt = latest.SampledAt;

        // The analysis is shared: a page may have asked for it already.
        _ = _store.RefreshHealth();
        if (_store.Health.AnalyzedAt == _analyzedAt)
        {
            return;
        }

        _analyzedAt = _store.Health.AnalyzedAt;
        bool settling = _samples <= _settledAt;

        // While settling, spikes are only passed over. A problem that lasts is told afterwards, if it is still there.
        IReadOnlyList<DiagnosticFinding> findings = settling && _center.IsHidden ? [] : _store.Health.Findings;
        IReadOnlyList<DiagnosticFinding> news = _incidents.Observe(findings, _analyzedAt);
        if (news.Count == 0 || !_center.IsHidden || settling)
        {
            return;
        }

        foreach (DiagnosticFinding finding in news)
        {
            _ = _unseen.RemoveAll(known => known.Metric == finding.Metric);
        }

        _unseen.InsertRange(0, news);
        DateTimeOffset now = _time.GetUtcNow();
        bool silent = now - _findingsAttentionAt < _policy.AttentionEvery;
        _findingsAttentionAt = silent ? _findingsAttentionAt : now;
        Raised?.Invoke(new FindingsAlert(server, silent, [.. _unseen]));
    }

    private void CHECK_CONNECTION()
    {
        if (_store.Server is not { } server)
        {
            return;
        }

        DateTimeOffset now = _time.GetUtcNow();
        if (_store.IsReconnecting)
        {
            _lostSince ??= now;
            TimeSpan lasted = now - _lostSince.Value;
            if (!_lossSettled && _center.IsHidden && lasted >= _policy.LostAfter)
            {
                _lossSettled = true;
                _lossAnnounced = true;
                bool silent = now - _lossAttentionAt < _policy.CoolDown;
                _lossAttentionAt = silent ? _lossAttentionAt : now;
                Raised?.Invoke(new ConnectionLostAlert(server, silent, lasted));
            }

            return;
        }

        if (_lostSince is { } since)
        {
            bool restored = _lossAnnounced && _center.IsHidden && _store.Status == ConnectionStatus.Connected;
            _lostSince = null;
            _lossSettled = false;
            _lossAnnounced = false;
            if (restored)
            {
                Raised?.Invoke(new ConnectionRestoredAlert(server, now - since));
            }
        }
    }
}
