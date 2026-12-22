// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Reports;

namespace Nalix.Dashboard.Domain.Metrics;

/// <summary>
/// Turns the cumulative counters of the process report into rates between two samples.
/// </summary>
public sealed class ProcessRates
{
    private Counter _cpu = Counter.Empty;
    private Counter _allocated = Counter.Empty;
    private Counter _collections = Counter.Empty;

    /// <summary>
    /// Feeds one process report and emits the rates since the previous one.
    /// </summary>
    /// <param name="process">The process section.</param>
    /// <param name="time">The sample time, Unix milliseconds.</param>
    /// <param name="emit">Receives each metric path and value.</param>
    public void Update(ReportNode process, long time, Action<string, double> emit)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(emit);

        if (process.TryGetNumber("CpuTimeMs", out double cpuMs)
            && process.TryGetNumber("ProcessorCount", out double cores)
            && cores > 0
            && _cpu.TryAdvance(time, cpuMs, out double cpuMsPerMs))
        {
            emit(MetricPaths.CpuPercent, Math.Clamp(cpuMsPerMs / cores * 100, 0, 100));
        }

        if (process.TryGetNumber("TotalAllocatedBytes", out double allocated) && _allocated.TryAdvance(time, allocated, out double bytesPerMs))
        {
            emit(MetricPaths.AllocationBytesPerSecond, bytesPerMs * 1000);
        }

        if (process.TryGetNumber("Gen0Collections", out double gen0)
            && process.TryGetNumber("Gen1Collections", out double gen1)
            && process.TryGetNumber("Gen2Collections", out double gen2)
            && _collections.TryAdvance(time, gen0 + gen1 + gen2, out double collectionsPerMs))
        {
            emit(MetricPaths.GcPerSecond, collectionsPerMs * 1000);
        }
    }

    // The last reading of a cumulative counter. A counter that goes backwards means the server restarted:
    // that interval has no meaningful rate.
    private struct Counter
    {
        private long _time;
        private double _value;

        public static Counter Empty => new() { _value = double.NaN };

        public bool TryAdvance(long time, double value, out double perMs)
        {
            double elapsedMs = time - _time;
            bool valid = elapsedMs > 0 && value >= _value;
            perMs = valid ? (value - _value) / elapsedMs : double.NaN;
            _time = time;
            _value = value;
            return valid;
        }
    }
}
