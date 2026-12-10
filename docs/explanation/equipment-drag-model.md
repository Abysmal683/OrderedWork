---
title: equipment-drag-model
owner: TBD
sources:
  - docs/explanation/equipment-drag-model.md
verified: 7d9fad6
status: stale
---

# Equipment drag model

This is the contract for the equipment UI drag. The goal is a small pointer
state machine; visuals never decide state.

## Validated state

The row and card drags are validated on `62ea536` and later card fixes:

- click does not start a visual drag;
- a different row/card becomes the target;
- the insertion line uses the destination axis;
- drop moves the entry;
- cancel/close clears state;
- drag completion runs before child controls consume `MouseUp`.

## Truth

The core owns one intent:

```text
DragIntent
  source: (surface, key, index)
  target: (surface, key, index)
  before: bool
  valid: bool
```

`MouseUp` commits or cancels exactly that intent. Visuals are projections of it.

## States

```text
Idle
  ↓ MouseDown over an item
Pending
  ↓ pointer reaches a different valid target and threshold
Dragging
  ↓ MouseUp
Drop or Cancel
```

- `Pending` creates no source, no ghost and no target.
- `Dragging` exists only after a valid different target.
- Returning to the source clears target and drag.
- `MouseUp` always clears, including after drop.
- Right-click never enters this machine.

## Stable keys

`UiDragState` now exposes both visual indices and opaque `SourceKey`/
`TargetKey`. Indices drive the line/target visual; keys drive the apply step so
filtering, grouping or insertion cannot silently retarget the drop. Group header
keys use the execution entry key; group row keys use `cell::def`.

## API (DR1 completed)

The final API is:

```text
Begin(int index, string key, Vector2 mouse)
Hover(UiDragTarget target, Vector2 mouse)
TryComplete(out UiDragResult result)
```

`UiDragTarget` carries `Index`, `Key`, `Before`; `UiDragResult` carries:

```text
SourceIndex / SourceKey
TargetIndex / TargetKey
Before
Moved
```

Rules:

- One result object replaces four/five `out` parameters.
- Source/target keys are opaque strings; never domain objects.
- Index is for rendering; key is for commit.
- Every surface uses keys; there is no index-only path.
- Do not introduce interfaces or inheritance per surface.

## Target

A target belongs to the same surface as its source. A Global source cannot target
Local; a Local source cannot target Global.

Target selection is one computation:

```text
Pointer -> surface row/card
-> index
-> before/after
-> same value used by ghost and commit
```

No duplicated index calculations in UI.

## Visual projections

- Floating icon: follows `Event.current.mousePosition`; represents the source.
- Insertion line/gap/target card: represents `(target, before)`; lives at the
  destination and never follows the pointer.
- Only one destination visual is active at a time.
- No visual is drawn in `Idle` or `Pending`.

## Ownership

One named state per surface:

- `Dialog_EquipmentEditor` owns `addedGlobalDrag`, `addedLocalCellDrag`,
  `addedLocalWeaponDrag`, `addedLocalGroupDrag`,
  `addedLocalGroupHeaderDrag`, `inventoryLocalDrag` and `inventoryCardDrag`.
- Pawn Required owns `requiredCardDrag`.
- Pawn sets/roles own `assignedSetDrag` for reordering assigned tags across a role list.
- `Window.draggable` is false while any surface state is pending or dragging.
- `UiScrollPane` yields `MouseDrag` while the owner is active.
- Cross-surface targets are rejected.
- Grouped header and row drags use the same `UiDragState`; the source row is
  never passed to `Hover`, and a center dead zone prevents before/after
  flicker. The solid body slot is still pending; line + floating ghost are
  active.

## Where to look

| Concern | Files |
|---|---|
| Drag state | `Source/UI/Layout/UiDragState.cs` |
| Visual primitives | `Source/UI/Layout/UiDragGhost.cs` (`UiDragAxis`) |
| Editor dispatch | `Source/UI/Dialogs/Dialog_EquipmentEditor.cs` |
| Added/list drag | `Source/UI/Dialogs/Dialog_EquipmentEditor.Added.cs` |
| Inventory drag | `Source/UI/Dialogs/Dialog_EquipmentEditor.Inventory.cs` |
| Required drag | `Source/UI/Dialogs/Dialog_WorkControlDetails.Equipment.Pawn.Inventory.Expected.cs` |
| Scroll | `Source/UI/Layout/UiScrollPane.cs` |
| Work Control reference | `Source/UI/MainTab/WorkControlInteraction.cs`, `Source/UI/Palette/WorkTypePaletteView.cs` |
| Tests | `Tests/OrderedWork.Tests/Program.cs` |

## API evidence

- `Event.current.mousePosition` is the UI pointer coordinate on mouse events.
- `Mouse.IsOver(rect)` is the row/card hit test inside the current GUI context.
- `Widgets.ButtonInvisible` is a control/click primitive; it is not the drag
  state machine.
- `Window.draggable` / `GUI.DragWindow` makes window background draggable; module
  hover must temporarily suppress it.
- `Event.current.Use()` stops the panel/scroll from consuming the same event.

## Debugging law

If the same drag issue fails twice:

1. Stop patching.
2. Inspect the API, web/known behavior and code from the entry point.
3. Add temporary logs for pending/activate/drop/cancel, source/target rect and
   before/after.
4. Remove logs only after the flow is confirmed.

## Acceptance

```text
click             -> no move, no ghost
click right       -> FloatMenu only
move in source    -> no activation
different target  -> drag + one destination visual
return to source  -> cancel
release no target -> cancel
release on target -> move exactly where the visual says
change surface    -> cancel
close             -> clear
```

## History

- `d199ab7`: D3 validated by the user.
- `07b5fd0`: D3 grouped gap; branch point for the clean drag reset.
- `9e2029d`: D4 Required migration; start of the complex regressions.
- `feat/equipment-v1`: historical branch with all attempts.
- `feat/equipment-drag-reset`: clean branch from `07b5fd0` for the rewrite.
