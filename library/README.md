# library

Binary build of `Nalix.Observability.Contracts` from
[`ppn-systems/nalix/extensions/observability/src/Nalix.Observability.Contracts`](https://github.com/ppn-systems/nalix/tree/master/extensions/observability/src/Nalix.Observability.Contracts).
The contracts are not published to NuGet, so the dashboard references this DLL directly.

Current build: nalix `master` at `2e40a61` (tag `v14.4.5`).

To refresh after a contract change, set `Nalix.SDK` in `Directory.Packages.props` to the published version, then run:

```bash
library/refresh.sh <path-to-nalix>
```

**Do not copy the DLL out of the nalix build.** The published packages are strong-named; a local nalix build is not.
A DLL built there references the unsigned assemblies and fails here with `CS0012` or `Could not load file or assembly
'Nalix.Abstractions, Version=…'`. The script compiles the same sources against the published packages, so identity and
version always match `Nalix.SDK`.
