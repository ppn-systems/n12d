// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text.Json;
using System.Text.Json.Nodes;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.FakeServer;

/// <summary>
/// The live reports of <c>reports.json</c>: what a real server answered, with the numbers of a busier one.
/// </summary>
/// <remarks>
/// Every value is fixed except three counters of the process. They grow with the clock at a constant rate, so the
/// dashboard always works out 25 % CPU and 4 MB/s of allocations. The file has no <c>ConcurrencyGate</c>: no component
/// of Nalix writes one.
/// </remarks>
public sealed class FakeReports
{
    // The dashboard has to put chunks together again. The real server splits by size, this one sooner, by count.
    private const int SectionsPerChunk = 5;

    private const int CpuMsPerMs = 2;
    private const int AllocatedBytesPerMs = 4096;

    private static readonly (RuntimeObservationTargets Target, string Name)[] s_sections =
    [
        (RuntimeObservationTargets.PROCESS, RuntimeObservationSections.Process),
        (RuntimeObservationTargets.DISPATCH, RuntimeObservationSections.Dispatch),
        (RuntimeObservationTargets.TASKS, RuntimeObservationSections.Tasks),
        (RuntimeObservationTargets.BUFFERS, RuntimeObservationSections.Buffers),
        (RuntimeObservationTargets.CONNECTIONS, RuntimeObservationSections.Connections),
        (RuntimeObservationTargets.INSTANCES, RuntimeObservationSections.Instances),
        (RuntimeObservationTargets.OBJECT_POOLS, RuntimeObservationSections.ObjectPools),
        (RuntimeObservationTargets.CONNECTION_GUARD, RuntimeObservationSections.ConnectionGuard),
        (RuntimeObservationTargets.CONCURRENCY_GATE, RuntimeObservationSections.ConcurrencyGate),
        (RuntimeObservationTargets.POLICY_RATE_LIMITER, RuntimeObservationSections.PolicyRateLimiter),
        (RuntimeObservationTargets.TOKEN_BUCKET_LIMITER, RuntimeObservationSections.TokenBucketLimiter),
        (RuntimeObservationTargets.SESSIONS, RuntimeObservationSections.Sessions),
        (RuntimeObservationTargets.LISTENERS, RuntimeObservationSections.Listeners),
        (RuntimeObservationTargets.PROTOCOLS, RuntimeObservationSections.Protocols),
    ];

    private readonly JsonElement _reports;
    private readonly long _startedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>Initializes a new instance of the <see cref="FakeReports"/> class.</summary>
    /// <param name="connections">The number of connections to report instead of the one in the file, to tell two servers apart.</param>
    /// <param name="without">Dot paths to leave out, as an older server or one without a component does.</param>
    /// <param name="values">Values to send instead of those in the file, each as <c>path=json</c>.</param>
    public FakeReports(int? connections = null, IReadOnlyList<string>? without = null, IReadOnlyList<string>? values = null)
    {
        using Stream file = typeof(FakeReports).Assembly.GetManifestResourceStream("reports.json")!;
        JsonNode reports = JsonNode.Parse(file)!;
        if (connections is { } count)
        {
            reports[RuntimeObservationSections.Connections]!["TotalConnections"] = count;
        }

        foreach (string path in without ?? [])
        {
            (JsonObject parent, string name) = LOCATE(reports, path);
            _ = parent.Remove(name);
        }

        foreach (string pair in values ?? [])
        {
            string[] parts = pair.Split('=', 2);
            (JsonObject parent, string name) = LOCATE(reports, parts[0]);
            parent[name] = JsonNode.Parse(parts[1]);
        }

        _reports = JsonSerializer.SerializeToElement(reports);
    }

    // A path that is not there would make a test about its absence pass for nothing.
    private static (JsonObject Parent, string Name) LOCATE(JsonNode reports, string path)
    {
        string[] names = path.Split('.');
        JsonObject parent = reports.AsObject();
        foreach (string name in names[..^1])
        {
            parent = parent[name]!.AsObject();
        }

        return parent.ContainsKey(names[^1]) ? (parent, names[^1]) : throw new ArgumentException("No report has " + path, nameof(path));
    }

    /// <summary>Writes the requested sections as they are at a moment.</summary>
    /// <param name="targets">The requested sections.</param>
    /// <param name="now">The moment, Unix milliseconds.</param>
    /// <returns>One or more chunks: the sections written and their JSON. A chunk with none means nothing was found.</returns>
    public IEnumerable<(RuntimeObservationTargets Written, byte[] Payload)> Sample(RuntimeObservationTargets targets, long now)
    {
        (RuntimeObservationTargets Target, string Name)[] found =
            [.. s_sections.Where(section => (targets & section.Target) != 0 && _reports.TryGetProperty(section.Name, out _))];
        if (found.Length == 0)
        {
            yield return (RuntimeObservationTargets.NONE, "{}"u8.ToArray());
        }

        foreach ((RuntimeObservationTargets Target, string Name)[] chunk in found.Chunk(SectionsPerChunk))
        {
            JsonObject payload = [];
            RuntimeObservationTargets written = RuntimeObservationTargets.NONE;
            foreach ((RuntimeObservationTargets target, string name) in chunk)
            {
                payload[name] = target == RuntimeObservationTargets.PROCESS ? PROCESS(now) : JsonObject.Create(_reports.GetProperty(name));
                written |= target;
            }

            yield return (written, JsonSerializer.SerializeToUtf8Bytes(payload));
        }
    }

    /// <summary>Finds the value of a metric.</summary>
    /// <param name="path">The dot path.</param>
    /// <returns>The value, or <see langword="null"/> when no report has it.</returns>
    public double? Find(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        JsonElement node = _reports;
        foreach (string name in path.Split('.'))
        {
            if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty(name, out node))
            {
                return null;
            }
        }

        return node.ValueKind == JsonValueKind.Number ? node.GetDouble() : null;
    }

    private JsonObject PROCESS(long now)
    {
        JsonObject process = JsonObject.Create(_reports.GetProperty(RuntimeObservationSections.Process))!;
        long elapsed = now - _startedAt;
        ADD(process, "UptimeMs", elapsed);
        ADD(process, "CpuTimeMs", elapsed * CpuMsPerMs);
        ADD(process, "TotalAllocatedBytes", elapsed * AllocatedBytesPerMs);
        return process;
    }

    private static void ADD(JsonObject report, string name, long amount) => report[name] = report[name]!.GetValue<long>() + amount;
}
