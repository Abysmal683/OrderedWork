---
title: Ordered Work — C4 containers
owner: TBD
sources:
  - Source/OrderedWork.csproj
  - Source/OrderedWork.Core/OrderedWork.Core.csproj
  - Tests/OrderedWork.Tests/OrderedWork.Tests.csproj
verified: 7d9fad6
status: draft
---

# C4 containers

| Container | Tech | Role |
|---|---|---|
| OrderedWork.dll | C# (RimWorld mod) | Harmony patches, UI, jobs, services |
| OrderedWork.Core.dll | C# (pure Core) | Models, resolver, editor context (testable without RimWorld) |
| OrderedWork.Tests | C# test runner | Core/profile rules (92/92) |

## Notes

- Core is kept RimWorld-free so tests run without Assembly-CSharp.
- `verify.ps1` builds all three and runs Core tests + localization parity.
