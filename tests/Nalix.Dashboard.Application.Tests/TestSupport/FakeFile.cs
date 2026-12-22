// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.History.Export;
using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.History.Export;

namespace Nalix.Dashboard.Application.Tests.TestSupport;

/// <summary>
/// Remembers the rows of an export and whether its file was saved.
/// </summary>
internal sealed class FakeFile : IHistoryDocuments, IHistoryDocument, IFileSaver, IFileDraft
{
    private byte[] _pending = [];

    public List<(long Time, double[] Values)> Rows { get; } = [];

    public int Appended { get; private set; }

    public string? SavedAs { get; private set; }

    public bool Dropped { get; private set; }

    public string ContentType => "text/test";

    public string FileExtension => ".test";

    public ReadOnlyMemory<byte> Pending => _pending;

    public IHistoryDocument Create(HistoryFileInfo info) => this;

    public byte[] Summarize(HistoryFileInfo info, IReadOnlyList<MetricSummary> summary) => [];

    public void ClearPending() => _pending = [];

    public void Begin()
    {
    }

    public int AddRow(long time, ReadOnlySpan<double> values)
    {
        Rows.Add((time, values.ToArray()));
        _pending = new byte[_pending.Length + 100];
        return 1;
    }

    public void End(IReadOnlyList<MetricSummary> summary)
    {
    }

    public void Dispose()
    {
    }

    public ValueTask SaveAsync(string fileName, string contentType, ReadOnlyMemory<byte> content) => throw new NotSupportedException();

    public ValueTask<IFileDraft> BeginAsync() => ValueTask.FromResult<IFileDraft>(this);

    public ValueTask AppendAsync(ReadOnlyMemory<byte> content)
    {
        Appended += content.Length;
        return ValueTask.CompletedTask;
    }

    public ValueTask SaveAsync(string fileName, string contentType)
    {
        SavedAs = fileName;
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        Dropped = true;
        return ValueTask.CompletedTask;
    }
}
