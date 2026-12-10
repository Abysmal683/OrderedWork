---
title: verification
owner: TBD
sources:
  - docs/reference/verification.md
verified: 7d9fad6
status: stale
---

# Build verification

Last reviewed: **2026-11-26**. Current suite: **76/76**.

## `scripts/verify.ps1`

Run from the repository root:

```powershell
pwsh scripts/verify.ps1
```

It performs:

1. `dotnet build Source/OrderedWork.csproj -c Release`
2. `dotnet run --project Tests/OrderedWork.Tests/OrderedWork.Tests.csproj -c Release`
3. EN/ES/ES-LatAm key parity and duplicate-key checks for all keyed files

It does **not** install the mod and it is **not** a CI workflow.

## Build path overrides

The project has local defaults, but no hardcoded path is required for another machine:

```powershell
pwsh scripts/verify.ps1 `
  -RimWorldDir "D:\path\to\RimWorld" `
  -HarmonyDir "D:\path\to\Harmony\Assemblies"
```

Equivalent MSBuild properties are `RimWorldDir` and `HarmonyDir`.

## Nullable and analyzers

| Project | Nullable | Analyzers |
|---|---|---|
| `OrderedWork.Core` | enabled | enabled; warning-free |
| `OrderedWork` main | enabled; all files migrated | enabled; nullable warnings as errors |
| Tests | disabled | not enabled |

The main project is nullable-enabled and warning-free. Keep new equipment/UI code free of `!` and per-frame allocations.

## CI

No host workflow is configured yet. The local verification command is the current gate; a CI job should call the same script once a host is chosen.