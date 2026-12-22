// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Diagnostics;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.Alerts;
using Nalix.Dashboard.Domain.Connection;
using Nalix.Dashboard.Domain.Diagnostics;

namespace Nalix.Dashboard.Application.Alerts;

/// <summary>
/// Watches the server for a user who turned notifications on, whatever page is open, and raises an alert when there is news
/// while the dashboard is hidden.
/// </summary>
/// <remarks>
/// It only brings together what is known and who has to decide: <see cref="IncidentTracker"/> and <see cref="LossTracker"/> say what is news,
/// <see cref="AttentionBudget"/> how it may appear. It has no timer of its own, which a browser would slow down in a
/// hidden page: it runs on every sample and on every attempt to reconnect.
/// </remarks>
public sealed class AlertWatcher : IDisposable
{
    private readonly DashboardStore _store;
    private readonly HealthMonitor _health;
    private readonly INotificationCenter _center;
    private readonly TimeProvider _time;
    private readonly IncidentTracker _incidents;
    private readonly SettlingPeriod _settling;
    private readonly AttentionBudget _findingsBudget;
    private readonly LossTracker _loss;
    private readonly AttentionBudget _lossBudget;
    private readonly List<DiagnosticFinding> _unseen = [];
    private bool _active;
    private bool _wasHidden;
    private string? _serverId;
    private long _analyzedAt;

    /// <summary>
    /// Initializes a new instance of the <see cref="AlertWatcher"/> class.
    /// </summary>
    /// <param name="store">The observed state.</param>
    /// <param name="health">The shared analysis.</param>
    /// <param name="center">The browser's notifications.</param>
    /// <param name="policy">When something is worth a notification.</param>
    /// <param name="time">The clock.</param>
    public AlertWatcher(DashboardStore store, HealthMonitor health, INotificationCenter center, AlertPolicy policy, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(health);
        ArgumentNullException.ThrowIfNull(center);
        ArgumentNullException.ThrowIfNull(policy);
        _store = store;
        _health = health;
        _center = center;
        _time = time;
        _incidents = new IncidentTracker(policy.CoolDown, policy.Recent);
        _settling = new SettlingPeriod(policy.SettlingSamples, policy.Gap);
        _findingsBudget = new AttentionBudget(policy.AttentionEvery, policy.AttentionPerHour);
        _loss = new LossTracker(policy.LostAfter);
        _lossBudget = new AttentionBudget(policy.CoolDown, policy.AttentionPerHour);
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

        // Looking at the dashboard takes the notifications away.
        _wasHidden = _center.IsHidden;
        _unseen.Clear();
        _findingsBudget.StartOver();
        _loss.Dismiss(_time.GetUtcNow());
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
        _loss.Reset();
        _unseen.Clear();
        _analyzedAt = 0;
        _settling.Restart(_store.SampleCount, _store.Latest?.SampledAt ?? 0);
    }

    private void CHECK_FINDINGS()
    {
        if (_store.Latest is not { } latest || _store.Server is not { } server)
        {
            return;
        }

        bool settling = _settling.Observe(_store.SampleCount, latest.SampledAt, _store.Settings.IntervalMs);

        // The analysis is shared: a page may have asked for it already.
        _ = _health.Refresh();
        if (_health.AnalyzedAt == _analyzedAt)
        {
            return;
        }

        _analyzedAt = _health.AnalyzedAt;

        // While settling, spikes are only passed over. A problem that lasts is told afterwards, if it is still there.
        IReadOnlyList<DiagnosticFinding> findings = settling && _center.IsHidden ? [] : _health.Findings;
        IReadOnlyList<DiagnosticFinding> news = _incidents.Observe(findings, _store.History, _analyzedAt, isSeen: !_center.IsHidden);
        if (news.Count == 0)
        {
            return;
        }

        foreach (DiagnosticFinding finding in news)
        {
            _ = _unseen.RemoveAll(known => known.Metric == finding.Metric);
        }

        // What does not appear now is in the next notification that does.
        _unseen.InsertRange(0, news);
        Attention attention = _findingsBudget.Ask(_time.GetUtcNow());
        if (attention != Attention.None)
        {
            Raised?.Invoke(new FindingsAlert(server, attention == Attention.Silent, [.. _unseen]));
        }
    }

    private void CHECK_CONNECTION()
    {
        if (_store.Server is not { } server)
        {
            return;
        }

        DateTimeOffset now = _time.GetUtcNow();
        switch (_loss.Observe(_store.IsReconnecting, _store.Status == ConnectionStatus.Connected, isWatched: !_center.IsHidden, now))
        {
            case LossNews.Lost:
                Attention attention = _lossBudget.Ask(now);
                if (attention == Attention.None)
                {
                    _loss.Dismiss(now);
                    break;
                }

                Raised?.Invoke(new ConnectionLostAlert(server, attention == Attention.Silent, _loss.Lasted));
                break;

            case LossNews.Restored:
                Raised?.Invoke(new ConnectionRestoredAlert(server, _loss.Lasted));
                break;
        }
    }
}
