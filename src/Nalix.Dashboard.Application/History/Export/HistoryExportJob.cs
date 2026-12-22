// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Ports;
using Nalix.Dashboard.Domain.Notices;

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// One export at a time as a page follows it: running, how far, and how it ended.
/// </summary>
/// <param name="exporter">Does the work.</param>
/// <param name="documents">Writes the summary.</param>
/// <param name="files">Saves the summary.</param>
public sealed class HistoryExportJob(HistoryExporter exporter, IHistoryDocuments documents, IFileSaver files) : IDisposable
{
    private CancellationTokenSource? _running;

    /// <summary>Raised after every piece.</summary>
    public event Action? Progressed;

    /// <summary>Gets a value indicating whether an export runs.</summary>
    public bool IsRunning => _running is not null;

    /// <summary>Gets how far it is.</summary>
    public HistoryExportProgress Progress { get; private set; }

    /// <summary>Gets what the last file describes.</summary>
    public HistoryFileInfo? Info { get; private set; }

    /// <summary>Gets the result, once finished.</summary>
    public HistoryExportResult? Result { get; private set; }

    /// <summary>Gets why the last export failed. A stopped one did not.</summary>
    public Notice? Error { get; private set; }

    /// <summary>Exports. Ignored while an export runs.</summary>
    /// <param name="info">What to export and how to describe it.</param>
    /// <returns>A task completing when it ended, in whatever way.</returns>
    public async Task RunAsync(HistoryFileInfo info)
    {
        if (IsRunning)
        {
            return;
        }

        Clear();
        Info = info;
        using CancellationTokenSource running = new();
        _running = running;
        try
        {
            Result = await exporter.RunAsync(info, ON_PROGRESS, running.Token);
        }
        catch (OperationCanceledException)
        {
            // Stopped by the user, who sees the choices again as they were.
        }
        catch (NoticeException ex)
        {
            Error = ex.Notice;
        }
        finally
        {
            _running = null;
        }
    }

    /// <summary>Stops the export; nothing is saved then.</summary>
    public void Stop() => _running?.Cancel();

    /// <summary>Forgets how the last export ended.</summary>
    public void Clear()
    {
        Progress = default;
        Info = null;
        Result = null;
        Error = null;
    }

    /// <summary>Saves the summary of the finished export as a file of its own.</summary>
    /// <returns>A task completing when the download is triggered.</returns>
    public async Task SaveSummaryAsync()
    {
        if (Info is { } info && Result is { } result)
        {
            await files.SaveAsync(HistoryFileName.Of(info) + "-summary.csv", "text/csv;charset=utf-8", documents.Summarize(info, result.Summary));
        }
    }

    /// <inheritdoc/>
    public void Dispose() => Stop();

    private void ON_PROGRESS(HistoryExportProgress progress)
    {
        Progress = progress;
        Progressed?.Invoke();
    }
}
