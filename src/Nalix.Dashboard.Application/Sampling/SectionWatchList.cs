// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Numerics;
using Nalix.Observability.Contracts;

namespace Nalix.Dashboard.Application.Sampling;

/// <summary>
/// Counts how many open views need each section, so one request can ask for exactly their union.
/// </summary>
public sealed class SectionWatchList
{
    private readonly int[] _watchers = new int[32];

    /// <summary>Gets the sections watched by at least one view.</summary>
    public RuntimeObservationTargets Targets { get; private set; }

    /// <summary>
    /// Watches <paramref name="targets"/> until the returned handle is disposed.
    /// </summary>
    /// <param name="targets">The sections a view needs.</param>
    /// <returns>The handle; disposing it twice is harmless.</returns>
    public IDisposable Add(RuntimeObservationTargets targets)
    {
        ADJUST(targets, +1);
        return new Handle(this, targets);
    }

    private void ADJUST(RuntimeObservationTargets targets, int delta)
    {
        for (uint rest = (uint)targets; rest != 0; rest &= rest - 1)
        {
            int bit = BitOperations.TrailingZeroCount(rest);
            RuntimeObservationTargets target = (RuntimeObservationTargets)(1u << bit);
            _watchers[bit] += delta;
            Targets = _watchers[bit] > 0 ? Targets | target : Targets & ~target;
        }
    }

    private sealed class Handle(SectionWatchList owner, RuntimeObservationTargets targets) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                owner.ADJUST(targets, -1);
            }
        }
    }
}
