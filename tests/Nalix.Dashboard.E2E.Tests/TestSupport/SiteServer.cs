// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Nalix.Dashboard.E2E.Tests.TestSupport;

/// <summary>
/// Serves the published site the way Cloudflare Pages does: a path without a file gets <c>index.html</c>, and
/// <c>/index.html</c> itself redirects to <c>/</c>.
/// </summary>
/// <remarks>Each server has its own port, so to the browser it is a site of its own with its own worker and storage.</remarks>
internal sealed class SiteServer : IAsyncDisposable
{
    /// <summary>The <c>&lt;meta&gt;</c> name that only the page of <see cref="PublishNextAsync"/> has.</summary>
    public const string NextMarker = "e2e-next-version";

    private const string Shell = "index.html";
    private const string AssetList = "service-worker-assets.js";
    private const string Worker = "service-worker.js";

    private static readonly FileExtensionContentTypeProvider s_types = new();

    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, byte[]> _replaced = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _missing = new();

    private SiteServer(WebApplication app) => _app = app;

    /// <summary>Gets the origin, for example <c>http://127.0.0.1:41234</c>.</summary>
    public string Url { get; private set; } = string.Empty;

    /// <summary>Gets the paths that name a file the site does not have; the fallback would hide them.</summary>
    public IReadOnlyCollection<string> Missing => _missing;

    /// <summary>Starts a server.</summary>
    /// <returns>The running server.</returns>
    public static async Task<SiteServer> StartAsync()
    {
        if (!File.Exists(Path.Combine(Paths.Site, Shell)))
        {
            throw new InvalidOperationException($"No published site in {Paths.Site}. Run: dotnet publish src/Nalix.Dashboard -c Release");
        }

        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        _ = builder.Logging.ClearProviders();
        _ = builder.WebHost.ConfigureKestrel(static options => options.Listen(IPAddress.Loopback, 0));

        SiteServer site = new(builder.Build());
        site._app.Run(site.ANSWER);
        await site._app.StartAsync();
        site.Url = site._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return site;
    }

    /// <summary>
    /// Replaces the site by its next version, as a deployment would: another page, its hash in the asset list, and
    /// another version of the worker.
    /// </summary>
    /// <returns>A task completing when the new version is served.</returns>
    public async Task PublishNextAsync()
    {
        byte[] page = await File.ReadAllBytesAsync(Path.Combine(Paths.Site, Shell));
        byte[] nextPage = Encoding.UTF8.GetBytes(REPLACE(Encoding.UTF8.GetString(page), "</head>", $"<meta name=\"{NextMarker}\" /></head>"));

        string assets = await File.ReadAllTextAsync(Path.Combine(Paths.Site, AssetList));
        string version = assets.Split("\"version\": \"")[1].Split('"')[0];
        string nextVersion = version + "-next";
        string nextAssets = REPLACE(assets, HASH(page), HASH(nextPage));
        nextAssets = REPLACE(nextAssets, $"\"{version}\"", $"\"{nextVersion}\"");

        string worker = await File.ReadAllTextAsync(Path.Combine(Paths.Site, Worker));

        // The worker last: it is what makes a browser look for the rest.
        _replaced[Shell] = nextPage;
        _replaced[AssetList] = Encoding.UTF8.GetBytes(nextAssets);
        _replaced[Worker] = Encoding.UTF8.GetBytes(worker + $"\n/* {nextVersion} */\n");
    }

    /// <summary>Stops answering, as when the network is gone.</summary>
    /// <returns>A task completing when the port is closed.</returns>
    public Task StopAsync() => _app.StopAsync();

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private async Task ANSWER(HttpContext context)
    {
        string path = context.Request.Path.Value!.TrimStart('/');
        if (path == Shell)
        {
            context.Response.Redirect("/", permanent: true, preserveMethod: true);
            return;
        }

        string file = IS_PUBLISHED(path) ? path : Shell;
        if (file == Shell && Path.HasExtension(path))
        {
            _missing.Enqueue(path);
        }

        context.Response.ContentType = s_types.TryGetContentType(file, out string? type) ? type : "application/octet-stream";
        context.Response.Headers.CacheControl = "no-cache";
        if (_replaced.TryGetValue(file, out byte[]? content))
        {
            await context.Response.Body.WriteAsync(content, context.RequestAborted);
        }
        else
        {
            await context.Response.SendFileAsync(Path.Combine(Paths.Site, file), context.RequestAborted);
        }
    }

    // Pages reads _headers and _redirects itself, and the deployment removes the compressed copies.
    private static bool IS_PUBLISHED(string path) =>
        path.Length > 0
        && !path.Contains("..", StringComparison.Ordinal)
        && path is not ("_headers" or "_redirects")
        && Path.GetExtension(path) is not (".br" or ".gz")
        && File.Exists(Path.Combine(Paths.Site, path));

    private static string HASH(byte[] content) => "sha256-" + Convert.ToBase64String(SHA256.HashData(content));

    private static string REPLACE(string text, string old, string with) =>
        text.Contains(old, StringComparison.Ordinal)
            ? text.Replace(old, with, StringComparison.Ordinal)
            : throw new InvalidOperationException($"The published site has no '{old}'.");
}
