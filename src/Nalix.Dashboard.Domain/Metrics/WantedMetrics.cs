// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// The metrics somebody asked for, which are kept even if they are in a long list.
/// </summary>
internal sealed class WantedMetrics
{
    private const int MaxFollowed = 16;

    private readonly List<string> _followed = [];
    private string[] _required = [];

    /// <summary>Gets the paths, each once.</summary>
    public string[] Paths { get; private set; } = [];

    /// <summary>Remembers a metric; the latest few are kept.</summary>
    /// <param name="path">The metric path.</param>
    public void Follow(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _ = _followed.Remove(path);
        if (_followed.Count >= MaxFollowed)
        {
            _followed.RemoveAt(0);
        }

        _followed.Add(path);
        UPDATE();
    }

    /// <summary>Remembers metrics until the next call, whatever else is followed.</summary>
    /// <param name="paths">The metric paths.</param>
    public void Require(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _required = [.. paths];
        UPDATE();
    }

    /// <summary>Tells whether a metric was asked for.</summary>
    /// <param name="path">The metric path.</param>
    /// <returns><see langword="true"/> when it was.</returns>
    public bool Contains(string path) => Array.IndexOf(Paths, path) >= 0;

    private void UPDATE() => Paths = [.. _followed.Union(_required)];
}
