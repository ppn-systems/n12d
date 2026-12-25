// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Globalization;
using System.Security.Cryptography;
using Nalix.Abstractions.Primitives;
using Nalix.Dashboard.FakeServer;
using Nalix.Hosting;
using Nalix.Hosting.Options;
using Nalix.Hosting.Protocols;

// Nalix.Dashboard.FakeServer [port]
//
//   N12D_FAKE_KEY          the access key; without it one is generated and printed
//   N12D_FAKE_CONNECTIONS  the number of connections it reports, to tell two servers apart
//   N12D_FAKE_WITHOUT      dot paths of the reports to leave out, separated by commas
//   N12D_FAKE_VALUES       values to send instead, as path=json (a number or null), separated by commas
//   NALIX_BASE_PATH        where Nalix keeps its configuration and certificate; without it a new temporary folder
//
// Prints READY once it accepts connections, and stops at the end of its input or on Ctrl+C.
ushort port = args.Length > 0 ? ushort.Parse(args[0], CultureInfo.InvariantCulture) : (ushort)57207;
string? given = Environment.GetEnvironmentVariable("N12D_FAKE_KEY");
string key = given ?? RandomNumberGenerator.GetHexString(64, lowercase: true);

string home = Environment.GetEnvironmentVariable("NALIX_BASE_PATH") ?? Directory.CreateTempSubdirectory("n12d-fake-server-").FullName;
Environment.SetEnvironmentVariable("NALIX_BASE_PATH", home);

Bytes32 accessKey = new(Convert.FromHexString(key));
string? connections = Environment.GetEnvironmentVariable("N12D_FAKE_CONNECTIONS");
FakeReports reports = new(
    connections is null ? null : int.Parse(connections, CultureInfo.InvariantCulture),
    LIST("N12D_FAKE_WITHOUT"),
    LIST("N12D_FAKE_VALUES"));
FakeHistory history = new(reports);

await using NetworkApplication server = NetworkApplication.CreateBuilder()
    .Configure<HostingOptions>(static options => options.DisableStartupBanner = true)
    .UseSecureConnections(Path.Combine(home, "certificate.private"))
    .MapHandlers(() => new AccessHandlers(accessKey))
    .MapHandlers(() => new ObservationHandlers(reports, history))
    .MapWebSocket<DefaultProtocol>()
        .OnPort(port)
        .WithPath("/ws/")
        .Bind()
    .Build();
await server.ActivateAsync();

Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"READY ws://localhost:{port}/ws/"));
if (given is null)
{
    Console.WriteLine($"Access key: {key}");
}

TaskCompletionSource stop = new(TaskCreationOptions.RunContinuationsAsynchronously);
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    _ = stop.TrySetResult();
};
_ = await Task.WhenAny(stop.Task, Console.In.ReadToEndAsync());

static string[]? LIST(string variable) => Environment.GetEnvironmentVariable(variable)?.Split(',', StringSplitOptions.RemoveEmptyEntries);
