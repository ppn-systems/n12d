// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// Builds metric paths once and hands out the same string on every later sample.
/// </summary>
/// <param name="capacity">The most paths kept.</param>
internal sealed class MetricPathCache(int capacity)
{
    private readonly Dictionary<(string Parent, string Child), string> _paths = [];

    /// <summary>Gets the path of a child.</summary>
    /// <param name="parent">The path of the parent.</param>
    /// <param name="child">The property name or item key.</param>
    /// <param name="separator"><c>.</c> for a property, <c>[</c> for an array item.</param>
    /// <returns>The path.</returns>
    public string Join(string parent, string child, char separator)
    {
        if (_paths.TryGetValue((parent, child), out string? path))
        {
            return path;
        }

        // Items come and go (connections, sessions). Starting over keeps the current ones cached; refusing new
        // entries would build the same strings again on every sample.
        if (_paths.Count >= capacity)
        {
            _paths.Clear();
        }

        path = separator == '[' ? $"{parent}[{child}]" : $"{parent}.{child}";
        _paths.Add((parent, child), path);
        return path;
    }

    /// <summary>Drops every path.</summary>
    public void Clear() => _paths.Clear();
}
