// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Diagnostics;
using Nalix.Dashboard.Domain.Notices;
using Nalix.Dashboard.Domain.Statistics;
using Nalix.Dashboard.Domain.Tests.TestSupport;

namespace Nalix.Dashboard.Domain.Tests.Statistics;

/// <summary>
/// Checks <see cref="LoadDetector"/> over random series against a slow reference that follows its rules word for word.
/// </summary>
public sealed class LoadDetectorModelTests
{
    private const double Warning = 80;
    private const double Critical = 90;

    [Fact]
    public void Detect_RandomSeries_SaysWhatTheReferenceSays()
    {
        LoadDetector detector = new(Warning, Critical);
        Dictionary<FindingSeverity, int> seen = [];
        int severalStretches = 0;
        for (int seed = 0; seed < 3000; seed++)
        {
            (long[] times, double[] values) = Series(seed);
            List<DiagnosticFinding> findings = [];
            detector.Detect("Test.Metric", times, values, findings);

            List<Told> expected = new Reference(times, values).Findings();
            Told[] actual = [.. findings.Select(static f => new Told(
                f.Severity,
                ((Quantity)f.Message.Args[0]).Value,
                f.Severity == FindingSeverity.Info ? 0 : ((Quantity)f.Message.Args[1]).Value,
                f.Since,
                f.At))];
            Assert.True(expected.SequenceEqual(actual), $"seed {seed}: expected {string.Join(' ', expected)}, got {string.Join(' ', actual)}");

            foreach (Told told in actual)
            {
                seen[told.Severity] = seen.GetValueOrDefault(told.Severity) + 1;
                severalStretches += told.Severity != FindingSeverity.Info && told.DurationMs < told.At - told.Since ? 1 : 0;
            }
        }

        // The series must reach what is being checked.
        Assert.All(Enum.GetValues<FindingSeverity>(), severity => Assert.True(seen.GetValueOrDefault(severity) > 200, severity.ToString()));
        Assert.True(severalStretches > 200, "several stretches");
    }

    // Phases of calm, load and load that dips; now and then a missing value or a pause.
    private static (long[] Times, double[] Values) Series(int seed)
    {
        Random random = new(seed);
        long step = random.Next(10) == 0 ? 30_000 : 1000;
        int count = random.Next(1, 700);
        long[] times = new long[count];
        double[] values = new double[count];
        long time = SeriesFixtures.Start;
        int phase = 0;
        int left = 0;
        for (int i = 0; i < count; i++)
        {
            if (left-- == 0)
            {
                phase = random.Next(4);
                left = random.Next(1, 90);
            }

            time += random.Next(80) == 0 ? random.Next(2, 200) * 1000L : random.Next(30) == 0 ? step / 3 : step;
            times[i] = time;
            double high = random.Next(phase == 1 ? 3 : 1, 5) >= 3 ? 95 : 85;
            bool isHigh = phase switch { 0 => random.Next(50) == 0, 1 => true, 2 => random.Next(8) != 0, _ => random.Next(4) != 0 };
            values[i] = random.Next(25) == 0 ? double.NaN : isHigh ? high + random.Next(5) : random.Next(60);
        }

        return (times, values);
    }

    private readonly record struct Told(FindingSeverity Severity, double Value, double DurationMs, long Since, long At);

    // Quadratic and naive on purpose.
    private sealed class Reference(long[] times, double[] values)
    {
        private readonly int[] _seen = [.. Enumerable.Range(0, values.Length).Where(i => !double.IsNaN(values[i]))];

        public List<Told> Findings()
        {
            List<Told> findings = [];
            List<List<int>> incidents = [];
            foreach (int i in _seen.Where(i => values[i] >= Warning))
            {
                if (incidents.Count == 0 || times[i] - times[incidents[^1][^1]] > 120_000)
                {
                    incidents.Add([]);
                }

                incidents[^1].Add(i);
            }

            foreach (List<int> incident in incidents)
            {
                int start = incident[0];
                int last = incident[^1];
                List<(int From, int To)> stretches = Stretches(start, last, Critical, 30_000);
                FindingSeverity severity = FindingSeverity.Critical;
                if (stretches.Count == 0)
                {
                    stretches = Stretches(start, last, Warning, 20_000);
                    severity = FindingSeverity.Warning;
                }

                if (stretches.Count > 0)
                {
                    double mean = stretches.SelectMany(s => _seen.Where(i => i >= s.From && i <= s.To)).Average(i => values[i]);
                    findings.Add(new Told(severity, Math.Round(mean, mean < 10 ? 1 : 0), stretches.Sum(s => times[s.To] - times[s.From]),
                        times[stretches[0].From], times[stretches[^1].To]));
                }
                else if (Enumerable.Range(0, start).Count(i => times[start] - times[i] <= 300_000) >= 5)
                {
                    double peak = incident.Max(i => values[i]);
                    findings.Add(new Told(FindingSeverity.Info, peak, 0, times[start], times[incident.First(i => values[i] == peak)]));
                }
            }

            return findings;
        }

        private List<(int From, int To)> Stretches(int start, int last, double limit, long lengthMs)
        {
            List<(int From, int To)> stretches = [];
            foreach (List<int> run in Unbroken().Select(r => r.Where(i => i >= start && i <= last).ToList()))
            {
                for (int end = 0; end < run.Count; end++)
                {
                    for (int begin = end; begin >= 0 && values[run[end]] >= limit; begin--)
                    {
                        if (values[run[begin]] < limit || end - begin + 1 < 5 || times[run[end]] - times[run[begin]] < lengthMs)
                        {
                            continue;
                        }

                        if (run.GetRange(begin, end - begin + 1).Count(i => values[i] >= limit) >= (end - begin + 1) * 0.8)
                        {
                            while (begin > 0 && values[run[begin - 1]] >= limit)
                            {
                                begin--;
                            }

                            Join(stretches, run[begin], run[end]);
                        }

                        // Only the shortest window counts.
                        break;
                    }
                }
            }

            return stretches;
        }

        private static void Join(List<(int From, int To)> stretches, int from, int to)
        {
            while (stretches.Count > 0 && from <= stretches[^1].To)
            {
                from = Math.Min(from, stretches[^1].From);
                stretches.RemoveAt(stretches.Count - 1);
            }

            stretches.Add((from, to));
        }

        // The samples, cut at every pause: a step longer than 3 s and than three times the longer of the two before it.
        private List<List<int>> Unbroken()
        {
            long seed = times.Length > 2 ? Math.Min(times[1] - times[0], times[2] - times[1]) : 0;
            List<long> steps = [seed, seed];
            List<List<int>> runs = [[]];
            for (int k = 0; k < _seen.Length; k++)
            {
                if (k > 0)
                {
                    long step = times[_seen[k]] - times[_seen[k - 1]];
                    if (step > Math.Max(3000, 3 * Math.Max(steps[^1], steps[^2])))
                    {
                        runs.Add([]);
                    }

                    steps.Add(step);
                }

                runs[^1].Add(_seen[k]);
            }

            return runs;
        }
    }
}
