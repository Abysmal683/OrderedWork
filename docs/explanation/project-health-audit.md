---
title: project-health-audit
owner: TBD
sources:
  - docs/explanation/project-health-audit.md
verified: 7d9fad6
status: stale
---

# Project health audit — 2026-11-24

Last reviewed: **2026-11-24**.


Working audit, not a user guide. It records structural findings that guide the next architecture pass.

## Snapshot

- `OrderedWork.Core` has no RimWorld, Verse or Unity reference.
- 57 automated tests pass; build is 0 warnings / 0 errors.
- Localization parity is 0 errors / 0 warnings.
- Legacy clothing code, fields, tests and keys are removed.
- Current shape: modular monolith with a functional core and RimWorld-facing adapters.

## Healthy parts

- Pure Core rules for rank, recommendation, focus, equipment resolution and pre-work allowlist.
- `EquipmentPlanBuilder`, `EquipmentStockService` and `EquipmentExecutionService` separate planning, stock lookup and job creation.
- `EquipmentOverridesMapper` is the single persistence-to-plan translation.
- `EquipmentItemDetails` is the single weapon/tool stat/tooltip source; it never creates a Thing.
- Profile, preset and equipment stores use atomic JSON mechanics with backups.
- Harmony entry points are thin; equipment pre-work and cancellation delegate to services.
- UI is split into topic partials and shared gadgets.
- Caches have documented invalidation.

## Main debt

## Editor structure\n\n`Dialog_EquipmentEditor` was split into `Cells`, `Added`, `Available` and `Weapon` partials; the main file now handles lifecycle, header, tabs and save/load.\n\n### 1. Core is mixed

`OrderedWork.Core` contains domain rules, infrastructure (`AtomicJsonRecordStore`, `EquipmentSetJsonStore`) and presentation (`EquipmentViewLayout`). It is reusable only after those concerns are separated.

### 2. Static composition

Services and stores are static and concrete. This is acceptable for one mod, but weakens replaceability and testability for a second consumer.

### 3. Runtime coverage

Automated tests do not execute Harmony, RimWorld jobs or Unity UI. Pre-work, cancellation, `TakeInventory`, gizmo, palette menus and old-save behavior still need in-game validation.

### 4. Documentation drift

Current docs are being normalized after the clothing/Overview removal. Historical material is now under `docs/explanation/archive/`.

### 5. No CI

`scripts/verify.ps1` is the local gate. No host workflow runs it.

## Priority

1. Run the in-game runtime checklist.
2. Keep current reference docs synchronized with behavior.
3. Separate Core into Domain, Infrastructure and Presentation namespaces/folders.
4. Extract shared code for medicine only if a second consumer is real.
5. Add CI when a host is selected.

## Non-goals

- No wholesale rewrite.
- No runtime `WorkGiverDef` clones.
- No interface ceremony without a second implementation or test fake.
- No global shared core with medicine until boundaries are explicit.
