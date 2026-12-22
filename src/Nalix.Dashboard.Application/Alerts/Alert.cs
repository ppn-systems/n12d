// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Application.Settings;
using Nalix.Dashboard.Domain.Diagnostics;

namespace Nalix.Dashboard.Application.Alerts;

/// <summary>
/// Something worth telling a user who is not looking at the dashboard.
/// </summary>
/// <param name="Server">The server it is about.</param>
/// <param name="Silent">Whether to update the notification already shown without calling attention again.</param>
public abstract record Alert(SavedServer Server, bool Silent);

/// <summary>New critical findings.</summary>
/// <param name="Server">The server they are about.</param>
/// <param name="Silent">Whether to update without calling attention again.</param>
/// <param name="Findings">One finding per incident since the user last looked, latest first.</param>
public sealed record FindingsAlert(SavedServer Server, bool Silent, IReadOnlyList<DiagnosticFinding> Findings) : Alert(Server, Silent);

/// <summary>The connection is lost and did not come back by itself.</summary>
/// <param name="Server">The server.</param>
/// <param name="Silent">Whether to update without calling attention again.</param>
/// <param name="Lasted">How long it has been lost.</param>
public sealed record ConnectionLostAlert(SavedServer Server, bool Silent, TimeSpan Lasted) : Alert(Server, Silent);

/// <summary>A lost connection that was announced is back.</summary>
/// <param name="Server">The server.</param>
/// <param name="Lasted">How long it was lost.</param>
public sealed record ConnectionRestoredAlert(SavedServer Server, TimeSpan Lasted) : Alert(Server, true);
