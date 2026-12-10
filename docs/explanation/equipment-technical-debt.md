---
title: equipment-technical-debt
owner: TBD
sources:
  - docs/explanation/equipment-technical-debt.md
verified: 7d9fad6
status: stale
---

# Equipment technical debt and simplification plan

Last reviewed: **2026-11-27**. Addable scanner is now incremental: 96 Things per UI batch, no full-map scan in one frame.

This document is the working plan for the pawn Equipment workspace. It does not
describe new behavior; it describes what should be simplified next.

## Why the workspace feels fragile

The same piece can be represented in four places:

1. `EquipmentEffectivePlan` (the resolved plan).
2. `EquipmentCatalogSnapshot` (valid cells and footprints).
3. `PawnWorkOrder.equipmentOverrides` (Ordered Work forced cells).
4. `Pawn_OutfitTracker.forcedHandler` (vanilla forced apparel).

The UI currently reads them independently. That is why a planned item can look
equipped, a vanilla forced item can look unforced, and the summary can disagree
with the cells until a cache refreshes.

Current caches and refresh points:

- `equipmentCatalogCache` (60 ticks in the pawn tab).
- `equipmentPawnPlanCache` (order version + 60 ticks).
- `equipmentAddCandidates` (30 ticks).
- `equipmentSetsCache` (250 ticks).
- `Inventory`/`Forced`/`Worn` maps rebuilt per draw.

## Target model

Create one pawn-scoped `PawnEquipmentSnapshot`:

```text
worn apparel
vanilla forced apparel
Ordered Work overrides
resolved plan
cells
candidates (apparel + primary weapons)
inventory groups
environment version
```

The snapshot is rebuilt once per bounded refresh (30–60 ticks) and invalidated
explicitly after:

- assignment changes;
- forced cell changes;
- vanilla forced changes;
- map stock changes that matter to Addable;
- jobs that start or finish equipping/removing.

Every view consumes the snapshot:
`Cells`, `Addable`, `Weapons`, `Inventory`, `Summary`, and the header.

## Forced-state service

Create `EquipmentForcedState` with one API:

```text
IsForced(Thing)
GetForced(cell)
SetForced(item, bool)
Clear(cell)
Version
```

It owns the synchronization between vanilla `OutfitForcedHandler` and
`PawnWorkOrder.equipmentOverrides`. The UI never reads or mutates either store
directly.

Rules:

- A worn item is locked through vanilla.
- A non-worn planned item is locked through the Ordered Work override.
- Unlocking clears both sources.
- Locking cancels a tracked wear/equip job for the same item.

## Job boundary

Keep job construction out of UI callbacks. One facade:

```text
EquipmentJobs.Wear(pawn, apparel)
EquipmentJobs.Equip(pawn, thing)
EquipmentJobs.Remove(pawn, apparel, destination)
EquipmentJobs.Drop(pawn, thing)
EquipmentJobs.CancelFor(pawn, thing)
```

`EquipmentExecutionService` should compose those operations, not contain direct
inventory/equipment mutations.

`EquipmentTransferTracker` should only finish a destination transfer after the
vanilla job ends.

## File split

Current summary scope: actual worn stat offsets and special comp features only; no weight, plan, weapon lines or body-group duplication.\n\nCompleted as a behavior-preserving split:

- `.Pawn.cs` — state, reset, header, coordination.
- `.Pawn.Cells.cs` — coverage, grid, cell menu, lock/remove.
- `.Pawn.Addable.cs` — modes, incremental scan, candidates/actions.
- `.Pawn.Inventory.cs` — Inventory view dispatch and Actual cards/add tile.
- `.Pawn.Inventory.Actual.Data.cs` — carried/inventory identity grouping.
- `.Pawn.Inventory.Actual.Actions.cs` — equip/use/drop menus and session order.
- `.Pawn.Inventory.Expected.cs` — Required cards and composition view.
- `.Pawn.Inventory.Expected.Actions.cs` — override mutations, picker callback,
  orphan pruning and plan invalidation.
- `.Pawn.Weapons.cs` — primary card, ghost, menu.
- `.Pawn.Summary.cs` — current-worn summary.
- `.Pawn.Helpers.cs` — labels, quality, tab/layer helpers.

## Order of work

The authoritative batch order is
[`odd/tasks/equipment-next-batches.md`](../../odd/tasks/equipment-next-batches.md).
B0 (inventory plan simplification) and B1 (general cleanup) are
behavior-preserving prerequisites for set groups, the gizmo and autonomy.

1. Extract the snapshot and make Cells/Summary read it.
2. Add `EquipmentForcedState` and move all lock/unlock paths to it.
3. Move job creation behind `EquipmentJobs` and remove direct `AddEquipment`/
   `Remove`/`TryAdd` calls from UI.
4. Split the partial and remove duplicate cache fields.
5. Add tests for:
   - planned vs worn vs forced cells;
   - lock/unlock across vanilla and Ordered Work;
   - cancel current/queued jobs;
   - removal destination and tracker;
   - snapshot invalidation.
6. Update the reference docs listed in the documentation plan.

## Documentation plan

Stale or incomplete:

- `README.md` (test count was stale; now corrected).
- `docs/reference/verification.md`.
- `docs/how-to/use-pawn-equipment-tab.md` (describes the old list/badges).
- `docs/reference/features.md`.
- `docs/reference/equipment-assignments.md`.
- `docs/reference/equipment-execution.md`.
- `docs/reference/ui-gadgets.md` (hover/scroll owners).
- `docs/how-to/validate-equipment-runtime.md`.

New documents:

- `docs/reference/pawn-equipment-workspace.md` — current UI and states.
- `docs/reference/equipment-forced-and-jobs.md` — forced sources and job flow.
- `docs/how-to/troubleshoot-equipment.md` — symptom → evidence → fix.

Do not keep a second "current state" in the README. Link it to
`STATUS.md`/`CHECKLIST.md` and generate or check test counts in `verify.ps1`.

## Acceptance criteria

- One refresh path owns the pawn workspace state.
- No UI path reads `forcedHandler` or `equipmentOverrides` directly.
- Planned-only items are visually distinct and cannot be locked as worn.
- Lock/unlock/cancel work through one service.
- Equipment view files stay under a bounded size.
- `verify.ps1` checks docs links and required documents.

## B2 simplification review (2026-12-01)

Do these in order; each slice must be behavior-preserving until its tests prove otherwise:

1. **Inventory read model first.** Add `Tags`, `Override`, `Target`, `Carried`, `Equipped` and `HasDemand` to `InventoryPlanEntry`. Put `demand = tags + override`, `available = carried + equipped`, `missing = max(0, demand - available)` in one helper. Required and execution consume it.
2. **One stock query.** `EquipmentStockService` currently repeats filtering for apparel, primary equipment and map items. Extract one cheap-filter pipeline: def index, spawned/wearer/forbidden, area, `ApparelPolicy`, `CanReserve`, score, `CanReach` last. Rename `FindAvailableInventoryThings` to a map-items-to-haul helper.
3. **Split `BuildDressJobs` by source.** Keep the plan build; extract apparel, primary and inventory job builders. Do not change action order in the split commit.
4. **Then E/C and reserve.** Add the equipped/carry projections and the per-tag reserve switch against the read model. Do not add a new inventory state enum; E is a projection, C is carry, Dynamic/Fixed remains inventory retention.
5. **Remove dead parameters/helpers.** `UiDragState.Hover` no longer uses its mouse parameter; delete it when the drag API is touched. Delete any helper with no caller before adding a new abstraction.

Open items: reserve switch default, E-plus-reserve count interpretation, safe carry-job interruption API, pinned E placement in actual inventory, and final weapon stat weights.

## Pattern review

- **Parameter Object** is already used by `UiDragTarget` and `UiDragResult`. It is a good fit for future `EquipmentCandidate`/`TagStatusSnapshot`; extend it rather than adding more `out` parameters.
- **State pattern** is not worth a class per `Idle/Pending/Dragging` right now. `UiDragState` is a small encapsulated state machine with tests and no allocations; keep it.
- **Tagged union / discriminated union** is the useful model for status: `FunctionActive + Coverage` already separates function from coverage safely. C#/Unity compatibility favors an enum plus readonly struct over inheritance.
- **Strategy pattern** is only justified when source selection (worn/inventory/ground) becomes genuinely polymorphic. A source enum and one candidate query are enough for now.
- **Result pattern**: `TryComplete(out UiDragResult)` is sufficient; do not introduce a full Result/Either hierarchy.