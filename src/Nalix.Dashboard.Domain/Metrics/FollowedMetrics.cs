// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// The metrics kept even if they are in a long list: the latest few somebody opened, and those that are required.
/// </summary>
internal sealed class FollowedMetrics
{
    /// <summary>The most opened metrics that are remembered.</summary>
    public const int MaxOpened = 16;

    private readonly List<string> _opened = [];
    private string[] _required = [];

    /// <summary>Gets their paths.</summary>
    public IReadOnlyList<string> Paths { get; private set; } = [];

    /// <summary>Tells whether a metric is one of them.</summary>
    /// <param name="path">The metric path.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool Contains(string path) => Paths.Contains(path);

    /// <summary>Adds a metric somebody opened, forgetting the one opened longest ago.</summary>
    /// <param name="path">The metric path.</param>
    public void Open(string path)
    {
        _ = _opened.Remove(path);
        if (_opened.Count >= MaxOpened)
        {
            _opened.RemoveAt(0);
        }

        _opened.Add(path);
        Paths = [.. _opened.Union(_required)];
    }

    /// <summary>Replaces the required metrics.</summary>
    /// <param name="paths">The metric paths.</param>
    public void Require(IEnumerable<string> paths)
    {
        _required = [.. paths];
        Paths = [.. _opened.Union(_required)];
    }
}
