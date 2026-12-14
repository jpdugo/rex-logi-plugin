---
title: "CS8795 on GeneratedRegex when the plugin build gets the targeting pack from NuGet"
date: 2026-12-13
category: build-errors
module: RexKeypadPlugin build (CI)
problem_type: build_error
component: tooling
symptoms:
  - "error CS8795: Partial method 'SnapshotBuilder.GeneratedWindowLabel()' must have an implementation part because it has accessibility modifiers"
  - "CI's Release build fails in RexKeypadPlugin.csproj while the dotnet test step stays green"
  - "Dependabot's SDK major bump (#2, 10.x to 11.0.101) failed CI"
root_cause: config_error
resolution_type: config_change
severity: high
framework_version: ".NET SDK 11.0.101 targeting net10.0"
tags: [ci, dotnet-sdk, source-generator, generatedregex, targeting-pack, analyzers, dependabot, cs8795]
---

# CS8795 on GeneratedRegex when the plugin build gets the targeting pack from NuGet

## Problem
Building `src/RexKeypadPlugin` fails with CS8795 on the `[GeneratedRegex]` method in `SnapshotBuilder` whenever the
`net10.0` targeting pack (`Microsoft.NETCore.App.Ref`) is restored from NuGet into `~/.nuget/packages` rather than
taken from the SDK's own `packs/` folder. An SDK of a newer major does that, because it does not bundle the older pack.
This is what failed Dependabot's SDK 11 PR (#2). Raising the SDK major by hand will break the same way until the
plugin's analyzer filter is changed.

## Symptoms
- CI job `check`, step `dotnet build RexKeypad.slnx -c Release`:
  `SnapshotBuilder.cs(11,34): error CS8795: Partial method 'SnapshotBuilder.GeneratedWindowLabel()' must have an implementation part ... [RexKeypadPlugin.csproj]`
- The earlier `dotnet test RexKeypad.slnx` step passes (78 tests). It builds only the test project and what it references
  (`RexKeypad.Core`, `RexKeypad.Core.Tests`), never `RexKeypadPlugin`, so the Release build is the first step that
  compiles the plugin.
- `RexKeypad.Core` compiles the same file without error. Only the plugin project, which compiles Core's sources in
  (`<Compile Include="../RexKeypad.Core/*.cs" />`), fails.

## What Didn't Work
- **Reading it as "SDK 11 breaks the code".** The earlier session closed #2 on the error alone and set Dependabot to
  ignore SDK majors (#8). That keeps CI green but leaves the cause in place for the day the major is raised by hand
  (session history).
- **Reproducing by retargeting to `net9.0`.** `LogiPluginApi` 6.4.2.3567 supports only `net10.0`, so restore fails
  with NU1202 before compilation.
- **Forcing a NuGet targeting pack with only `NetCoreTargetingPackRoot`.** The SDK then stops with NETSDK1226
  ("Prune Package data not found"). `AllowMissingPrunePackageData=true` gets past it.
- **Deleting the `Analyzer Remove` line.** CS8795 goes away, but LogiPluginApi's StyleCop analyzers come back and
  fail the build with SA1633, SA1503, SA1201, SA1649 and others (`TreatWarningsAsErrors` is on).

## Solution
**Root cause:** the `DropPluginApiAnalyzers` target in `src/RexKeypadPlugin/RexKeypadPlugin.csproj` removes every
`Analyzer` item whose path contains `/.nuget/packages/`. It does this to drop the StyleCop and NetAnalyzers that
LogiPluginApi brings along. The regex source generator (`System.Text.RegularExpressions.Generator.dll`) ships in the
targeting pack's `analyzers/dotnet/cs/` folder. When that pack comes from NuGet, its path is under
`~/.nuget/packages/microsoft.netcore.app.ref/`, so the filter drops the generator too. `GeneratedWindowLabel()` then
has no generated implementation, and the compiler reports CS8795.

**Reproduce on the current SDK without installing a new major** (run it in a throwaway copy, e.g. `git archive HEAD | tar -x -C <dir>`):

```sh
mkdir -p empty
CI=true dotnet build src/RexKeypadPlugin -c Release \
  -p:NetCoreTargetingPackRoot=$PWD/empty -p:AllowMissingPrunePackageData=true
# -> CS8795 in SnapshotBuilder.cs, with the same message as #2's CI run
```

To list which generator path the plugin gets, add `-restore -t:ResolveTargetingPackAssets -getItem:Analyzer` to an
`msbuild` call with the same properties.

**Fix (checked in a throwaway copy, not applied to the tree yet):** stop the filter from matching the targeting pack:

```xml
<Analyzer Remove="@(Analyzer)"
          Condition="$([System.String]::Copy('%(Analyzer.Identity)').Contains('/.nuget/packages/'))
                     and !$([System.String]::Copy('%(Analyzer.Identity)').Contains('/microsoft.netcore.app.ref/'))" />
```

With this change the plugin builds both with the forced NuGet pack and normally, and StyleCop stays out.

## Why This Works
The filter's purpose is to drop the analyzers that arrive through LogiPluginApi's package graph. "Comes from
`~/.nuget/packages`" was only a stand-in for that, and it holds only while the SDK supplies the targeting pack from
its own folder. Leaving out `microsoft.netcore.app.ref` keeps the framework's own source generators (Regex,
System.Text.Json, LibraryImport and the others) wherever the pack is restored from.

## Prevention
- Before raising the SDK major in `global.json`, apply the fix above and run the reproduction. Per the earlier
  session's decision (#8), the major follows the .NET version the Logi Plugin Service runs, so this is a manual step.
- A CI step that builds the plugin with the two forcing properties would catch any return of the filter problem. It is
  recommended, not added, because it changes the workflow and fails on the current tree until the fix lands.
- When reading CI results, remember that a green `dotnet test` says nothing about `RexKeypadPlugin`. Only the Release
  build compiles it.

## Related Issues
- #2: Dependabot SDK 10 to 11 bump; its CI failed with CS8795, and it was closed.
- #8: Dependabot ignores SDK majors from then on (`.github/dependabot.yml`, `dotnet-sdk` entry).
