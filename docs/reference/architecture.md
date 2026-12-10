---
title: Architecture
owner: TBD
sources:
  - Source/**
verified: 7d9fad6
status: stale
---

# Architecture

Last reviewed: **2026-11-24**.

Ordered Work is a modular monolith with a pure rule core and RimWorld-facing adapters. It is not a formal ports-and-adapters stack yet.

## Dependency direction

```text
UI / Harmony / Startup / Mod host
        ↓
Config + Game + Services
        ↓
OrderedWork.Core
```

`OrderedWork.Core` has no `RimWorld`, `Verse` or `UnityEngine` reference.

## Current layers

| Layer | Responsibility | Examples |
|---|---|---|
| Core domain | Pure rules and models | `DenseRank`, `EquipmentResolver`, `EquipmentModels`, `EquipmentAssignmentRules`, `EquipmentPreWorkRules` |
| Core infrastructure | Portable persistence mechanics | `AtomicJsonRecordStore`, `EquipmentSetJsonStore` |
| Core presentation | View-only layout state | `EquipmentViewLayout` |
| Config | Profile/set storage and RimWorld config adapters | `WorkConfigStore`, `EquipmentSetStore`, `WorkConfigProfileService` |
| Game | Scribe/save state and runtime trackers | `PawnWorkOrder`, `PolicyModels`, `OrderedWorkGameComponent` |
| Services | RimWorld application adapters | `EquipmentCatalogBuilder`, `EquipmentPlanBuilder`, `EquipmentStockService`, `EquipmentExecutionService`, `EquipmentPreWorkService` |
| UI | Windows, panels, gadgets and input | `Dialog_WorkControlDetails`, `Dialog_EquipmentEditor`, `WorkControlRows` |
| Entry points | Harmony, startup and mod composition | `Source/Harmony`, `OrderedWorkStartup`, `OrderedWorkMod` |

## Real seams

- `EquipmentPlanBuilder`: persisted assignment → pure `EquipmentPlan`.
- `EquipmentStockService`: map stock/reachability/reservation lookup.
- `EquipmentCatalogBuilder`: RimWorld defs → catalog snapshot.
- `EquipmentExecutionService`: plan → vanilla jobs.
- `WorkConfigStore` and `EquipmentSetStore`: persistence adapters.
- `EquipmentDressTracker`/`EquipmentDressTracker`: weak runtime state.

## Runtime state

- `PawnWorkOrder` is loaded and normalized at save boundaries and when created.
- `GetEntry` is nullable and does not normalize on every read.
- The Work Control lane cache is a `ConditionalWeakTable` keyed by pawn.
- `manualMaxCache` is deliberately tick-scoped and cleared on tick changes.

## Rules

1. Core must not reference RimWorld, Verse or Unity.
2. Core must not read files or inspect live pawns.
3. UI must not reimplement planning. Use `EquipmentPlanBuilder` and the services.
4. Persistence owns atomic writes; feature code must not write JSON directly.
5. Harmony patches stay thin and delegate to services.
6. Do not add an interface until there is a second implementation, a test fake, or a real consumer.

## Known boundary debt

- `EquipmentViewLayout` is presentation inside Core.
- `AtomicJsonRecordStore` and `EquipmentSetJsonStore` are infrastructure inside Core.
- `WorkConfigProfileService` lives under Config but reads RimWorld defs.
- `PawnWorkOrder` combines save state and domain lists.
- Tests cover Core and profile mechanics, not Harmony or RimWorld jobs.

## Extraction path

For a future medicine mod, do not share all of `OrderedWork.Core`.

1. Freeze current behavior and finish runtime validation.
2. Separate Core folders/namespaces into Domain, Infrastructure and Presentation.
3. Share only generic infrastructure and, if both mods need it, a small work-priority domain.
4. Keep equipment, RimWorld adapters, stores and UI in this mod.
5. Add interfaces only at the shared boundary if a second consumer exists.

Avoid a single `Abyss.Core` that contains equipment, medicine, work and UI. That recreates the god module problem.
