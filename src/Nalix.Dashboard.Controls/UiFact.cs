// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

namespace Nalix.Dashboard.Controls;

/// <summary>
/// A short fact beside a number.
/// </summary>
/// <param name="Text">The fact.</param>
/// <param name="IsNotable">Whether it should catch the eye. That is no judgement: a problem has a tone.</param>
public readonly record struct UiFact(string Text, bool IsNotable = false);
