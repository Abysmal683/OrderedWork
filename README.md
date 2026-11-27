# Ordered Work

Ordered Work is a RimWorld 1.7 work-management mod. It orders WorkTypes and WorkGivers, supports split/merge editing, and adds per-pawn Work Control, schedule presets, hourly focus, zones and an Equipment system.

It does not delete WorkTypes or WorkGivers.

> Current build: **0.3.0-alpha.338**. Automated state: **76/76 tests**, 0 warnings, EN/ES/ES-LatAm parity. Test in a throwaway colony; do not use it in a main save.

**Documentation reviewed:** 2026-11-26.

## Start here

| I need to... | Read |
|---|---|
| Install the mod | [How to install](docs/how-to/install.md) |
| Use Work Control | [How to use Work Control](docs/how-to/use-work-control.md) |
| Use the pawn Equipment tab | [How to use the pawn Equipment tab](docs/how-to/use-pawn-equipment-tab.md) |
| Create and edit equipment sets | [How to edit equipment sets](docs/how-to/edit-equipment-sets.md) |
| Configure work rules and split/merge | [How to configure work rules](docs/how-to/configure-work-rules.md) |
| Configure hourly focus | [How to configure hourly focus](docs/how-to/schedule-focus.md) |
| Build, test or install a dev build | [How to build and test](docs/how-to/develop.md) |
| Prepare a feature or extension | [How to prepare a change](docs/how-to/prepare-change.md) |
| Before touching a module | [Change safety checklist](docs/how-to/change-safety.md) |
| Look up current behavior | [Features and limitations](docs/reference/features.md) |
| Understand Equipment behavior | [Equipment assignments](docs/reference/equipment-assignments.md) · [Execution](docs/reference/equipment-execution.md) · [Settings](docs/reference/equipment-settings.md) |
| Understand the architecture | [Architecture](docs/reference/architecture.md) |

Full documentation map: [docs/README.md](docs/README.md).

## Quick install

1. Copy this folder to `RimWorld/Mods/OrderedWork`.
2. Enable it after work-related mods.
3. Back up the save before enabling.

## Build and test

```powershell
pwsh scripts/verify.ps1
```

The script builds, runs the 76 Core/profile tests and checks keyed localization parity. Build paths can be overridden with `RimWorldDir` and `HarmonyDir`; see [verification.md](docs/reference/verification.md).

Install both `OrderedWork.dll` and `OrderedWork.Core.dll` from `Assemblies`.

## Project state

- [STATUS.md](STATUS.md) — current implementation and runtime gaps.
- [CHECKLIST.md](CHECKLIST.md) — current verified, pending and deferred work.
- [CHANGELOG.md](CHANGELOG.md) — version history.
- [Credits](docs/reference/credits.md) — compatibility references and licensing posture.

Historical material lives under [docs/explanation/archive](docs/explanation/archive/).
