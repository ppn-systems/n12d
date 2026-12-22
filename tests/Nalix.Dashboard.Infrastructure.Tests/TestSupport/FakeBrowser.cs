// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using Microsoft.JSInterop;

namespace Nalix.Dashboard.Infrastructure.Tests.TestSupport;

/// <summary>
/// The two storage areas of a browser tab, behind the calls of <c>n12d.js</c>.
/// </summary>
internal sealed class FakeBrowser : IJSRuntime
{
    public Dictionary<string, string> Local { get; init; } = [];

    public Dictionary<string, string> Session { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        Dictionary<string, string> area = (string)args![0]! == "session" ? Session : Local;
        string key = (string)args[1]!;
        switch (identifier)
        {
            case "n12d.storage.get":
                return ValueTask.FromResult((TValue)(object?)area.GetValueOrDefault(key)!);
            case "n12d.storage.set":
                area[key] = (string)args[2]!;
                break;
            case "n12d.storage.remove":
                _ = area.Remove(key);
                break;
            default:
                throw new InvalidOperationException(identifier);
        }

        return ValueTask.FromResult<TValue>(default!);
    }
}
