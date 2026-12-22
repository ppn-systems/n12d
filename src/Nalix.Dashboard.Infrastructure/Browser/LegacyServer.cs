// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Nalix.Dashboard.Domain.Connection;

namespace Nalix.Dashboard.Infrastructure.Browser;

/// <summary>
/// The one server that earlier versions kept inside <c>n12d.settings</c>, read to carry it over.
/// </summary>
/// <param name="Endpoint">Where to reach it.</param>
/// <param name="RememberKey">Whether its key was kept across browser restarts.</param>
internal sealed record LegacyServer(ServerEndpoint? Endpoint, bool RememberKey);
