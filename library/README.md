# library

Binary build of `Nalix.Observability.Contracts` from
[`ppn-systems/nalix/extensions/observability/src/Nalix.Observability.Contracts`](https://github.com/ppn-systems/nalix/tree/master/extensions/observability/src/Nalix.Observability.Contracts).
The contracts are not published to NuGet, so the dashboard references this DLL directly.

Refresh after a contract change:

```bash
dotnet build <nalix>/extensions/observability/src/Nalix.Observability.Contracts -c Release
cp <nalix>/extensions/observability/src/Nalix.Observability.Contracts/bin/Release/net10.0/Nalix.Observability.Contracts.{dll,xml} library/
```

**Keep versions in lockstep.** The DLL references the Nalix assemblies of the nalix commit it was built from
(`src/Version.props`). Set `Nalix.SDK` in `Directory.Packages.props` to that same version, or the dashboard fails at
start-up with `Could not load file or assembly 'Nalix.Abstractions, Version=…'`.
