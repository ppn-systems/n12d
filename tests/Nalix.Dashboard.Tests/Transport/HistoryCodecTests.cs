// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Text;
using Nalix.Dashboard.Domain.History;
using Nalix.Dashboard.Tests.TestSupport;
using Nalix.Dashboard.Transport;

namespace Nalix.Dashboard.Tests.Transport;

/// <summary>
/// Tests for HistoryCodec.
/// </summary>
public sealed class HistoryCodecTests
{
    [Test]
    public void WriteQuery_CatalogOmitsPointsAndMetrics()
    {
        Check.Equal("""{"from":1,"to":2}""", Encoding.UTF8.GetString(HistoryCodec.WriteQuery(1, 2, 9, []).Span));
        Check.Equal("""{"from":1,"to":2,"points":9,"metrics":["a.b"]}""", Encoding.UTF8.GetString(HistoryCodec.WriteQuery(1, 2, 9, ["a.b"]).Span));
    }

    [Test]
    public void ReadSeries_KeepsRequestOrder_AndMapsNullToNaN()
    {
        byte[] json = Encoding.UTF8.GetBytes("""{"from":0,"to":20,"step":10,"t":[0,10],"series":{"b":{"avg":[1,null],"max":[2,null]},"a":{"avg":[3,4],"max":[5,6]}}}""");
        HistorySeries series = HistoryCodec.ReadSeries(json, ["a", "missing", "b"]);
        Check.Equal("a,b", string.Join(',', series.Metrics.Select(static m => m.Name)));
        Check.Equal(10L, series.StepMs);
        Check.True(double.IsNaN(series.Metrics[1].Average[1]), "null bucket is NaN");
    }
}
