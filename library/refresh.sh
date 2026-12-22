#!/usr/bin/env bash
# Rebuilds Nalix.Observability.Contracts.{dll,xml} from a nalix checkout.
#
#   library/refresh.sh <path-to-nalix>
#
# The contracts are compiled against the published Nalix packages, at the version in Directory.Packages.props.
# A plain build inside the nalix repository references its own unsigned projects instead, while the packages are
# strong-named, so that DLL does not load next to them.
set -euo pipefail

nalix=$(cd "${1:?usage: library/refresh.sh <path-to-nalix>}" && pwd)
library=$(cd "$(dirname "$0")" && pwd)
source="$nalix/extensions/observability/src/Nalix.Observability.Contracts"
version=$(sed -n 's/.*Include="Nalix\.SDK" Version="\([^"]*\)".*/\1/p' "$library/../Directory.Packages.props")
[ -d "$source" ] || { echo "No contracts project in $nalix" >&2; exit 1; }
[ -n "$version" ] || { echo "Nalix.SDK version not found in Directory.Packages.props" >&2; exit 1; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cat > "$work/Nalix.Observability.Contracts.csproj" <<PROJECT
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>preview</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <IsAotCompatible>true</IsAotCompatible>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <DebugType>none</DebugType>
    <Version>$version</Version>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="$source/**/*.cs" Exclude="$source/bin/**;$source/obj/**" />
    <PackageReference Include="Nalix.Codec" Version="$version" />
    <ProjectReference Include="$nalix/analyzers/Nalix.Analyzers.Generators/Nalix.Analyzers.Generators.csproj"
                      OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
  </ItemGroup>
</Project>
PROJECT

dotnet build "$work" -c Release -o "$work/out"
cp "$work/out/Nalix.Observability.Contracts.dll" "$work/out/Nalix.Observability.Contracts.xml" "$library/"
echo "library/ now holds the contracts for Nalix $version."
