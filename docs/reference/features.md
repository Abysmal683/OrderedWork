---
title: Features and limitations
owner: TBD
sources:
  - Source/**
verified: 7d9fad6
status: stale
---

# Features and limitations

Last reviewed: **2026-11-26**. Version: `0.3.0-alpha.338`.

## What it does

- Orders WorkTypes and WorkGivers.
- Splits a WorkType from a base type plus selected Givers.
- Merges Givers into an existing WorkType.
- Adds per-pawn Work Control with selection, filters, drag/drop and recommendations.
- Stores schedule presets, hourly focus and zone policy per pawn.
- Stores global equipment sets and per-pawn role assignments.
- Executes equipment through vanilla `Wear`/`Equip` and `TakeInventory` jobs.
- Prepends dressing before allowlisted work and cancels pending dress jobs on interruption.

It does not delete WorkTypes or WorkGivers.

## Work and policy

- JSON profiles store WorkType order, Giver order, split/merge state, visibility and reference baseline.
- `active`, `pending` and `reference` files use atomic writes and backups.
- Split WorkTypes copy work tags, skills, life-stage, mech and trait/backstory constraints.
- Hidden WorkTypes remain configured but leave the Work tab and Work Control.
- Work Control follows the colonist bar, uses `Find.Selector`, and persists per-pawn order in the save.
- Schedule presets, hourly focus and zones follow the implemented policy slices.
- Equipment is an additional system controlled by `equipmentEnabled`.

## Equipment

- WorkType assignment belongs in `WorkTypeConfig.EquipmentSetId`.
- Pawn roles: Mandatory, Emergency, Principal.
- Priority: Forced/Locked > Mandatory > Emergency > WorkType > Principal.
- Multiple complementary sets are allowed for Mandatory/Emergency/Principal; one WorkType set per WorkType.
- The editor is neutral; `Open editor` is both view and edit.
- `Equip now` uses vanilla reservations and jobs.
- Forced cells read vanilla `OutfitForcedHandler` plus Ordered Work overrides; removal/drop queues vanilla jobs.
- Pre-work uses an allowlist and `StartJob` priority Last.
- Interruption removes remaining dress jobs and preserves original work.
- Inventory is queued after apparel and primary equipment.
- Legacy clothing code, fields, presets and keys are removed; old files are ignored.

## Known limitations

- Runtime verification is still required for Harmony, pre-work, cancellation, gizmo, palette menus and `TakeInventory`.
- The Work tab column order is applied from the profile at generation time; per-frame hooks are removed. Alternate Work-tab replacements still need compatibility checks.
- Equipment search starts at the current worktable when one exists; otherwise at the pawn. Remote work has no workstation/home anchor yet.
- Doctor non-urgent work, Growing cooldown, bulk zone, multi-pawn editing and assigned-workbench priority remain deferred.
- Custom equipment reservations and advanced layout are not implemented.
- The pawn Equipment workspace is three-column: Cells/Weapons, Addable/Summary, Sets. It uses actual worn gear for Summary and distinguishes planned items with `P`.
- The color registry has no picker.
- The `Sort by WorkType` header button is not implemented.
- Not safe for a main save; use a throwaway colony.

## Non-goals

- No runtime `WorkGiverDef` cloning.
- No zone creation; only existing allowed areas.
- No parallel schedule/apparel/area systems.
- No full compatibility while replacing the vanilla Work tab.
