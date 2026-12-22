// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Domain.Notices;

/// <summary>
/// A metric value inside a notice. The view writes it in the metric's own unit.
/// </summary>
/// <param name="Metric">The metric path, whose name implies the unit.</param>
/// <param name="Value">The value.</param>
public sealed record Quantity(string Metric, double Value);
