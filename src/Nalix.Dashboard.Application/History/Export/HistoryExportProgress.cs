// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Application.History.Export;

/// <summary>
/// How far an export is.
/// </summary>
/// <param name="Done">The part of the period that is in the file, 0 to 1.</param>
/// <param name="Rows">The rows written.</param>
/// <param name="Bytes">The bytes written.</param>
/// <param name="Remaining">The time left at the pace so far, once there is a pace.</param>
public readonly record struct HistoryExportProgress(double Done, long Rows, long Bytes, TimeSpan? Remaining);
