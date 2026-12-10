---
title: edit-equipment-sets
owner: TBD
sources:
  - docs/how-to/edit-equipment-sets.md
verified: 7d9fad6
status: stale
---

# How to edit and save equipment sets

Last reviewed: **2026-11-24**.


1. Open `Work Control → Equipment`.
2. Open the equipment editor.
3. Select a cell to filter `Available`, or skip this step to work globally. Shift-click a cell to toggle it in a multi-cell selection.
4. Right-click a candidate under `Available` to add it to every covered cell.
5. In `Added`, left-click selects metadata; drag the grip `≡` to reorder local priority; double-click or right-click removes the footprint.
6. Use the top actions:
   - the set-name button opens the equipment-set list and loads an existing set;
   - `New set...` creates an empty set from zero;
   - `Save` overwrites the current set by Id;
   - `Save As...` creates a renamed copy with a new Id.
7. Delete remains inside the load manager. Deleting the current set clears the editor and shows Load/New actions.
8. If the editor has unsaved changes, closing/load/new asks:
   - `Save`
   - `Discard`
   - `Cancel`

Names are edited only in `New` or `Save As...`. The current set name is read-only.

Equipment sets are stored under `Config/OrderedWork/EquipmentSets`. Legacy `ClothingPresets` are ignored.

## Unsaved prompt

Closing or loading while dirty opens a modal window. The editor stays visible behind it, but the modal blocks background input.

## Inventory

- Click the `+` card to open inventory candidates in `Available`.
- Search, then left-click to select metadata; right-click or double-click adds.
- Use `+` / `-` on a card to change count: normal x1, Shift x10, Ctrl x100, Ctrl+Shift x1000.
- Reaching zero removes the item.
- Inventory can hold reserve weapons.
- Click a card to open its local list; drag a card or a local row past the movement threshold to preview the move, then drop to change the shared `ExecutionOrder`. A click only selects. Dragging a card does not require opening Local.
- Inventory cards render in that same order, so card drag and local drag stay synchronized.

## Added scopes

- `Global` lists every cell with at least one added apparel, in dressing order.
- `Local` lists the selected cell alternatives.
- The search field filters the active scope.
- A single global click selects the cell; double-click switches to local.
- Right-click a global row to remove that cell completely and matching apparel from the other cells, after confirmation.
- Use `Group` to keep cells with the same primary apparel together.
- Drag a global row to change the dressing order.

## Editor layout

The upper work area is split into three columns:

```text
Cells | Added | Available
```

Metadata stays below them. The tabs are the six vanilla apparel layers plus `Other` for modded layers; rows are body-part groups.

## General and cell modes

- With no cell selected, `Available` shows all allowed apparel.
- Select a cell to filter candidates to that exact cell.
- Hovering a candidate outlines its footprint.
- Empty target cells show the candidate icon at 50%; occupied cells only get the outline.

## Metadata

- Clear the cell selection to see all allowed apparel in `Available`.
- Select an added alternative to show its detail.
- `Summary` lists the active set's body-part/layer coverage and armor values.
- `Detail` shows material, default quality, and the vanilla stats report.
- `Info card` opens `Dialog_InfoCard` for the selected item.
- The editor uses default material/quality; the pawn Equipment tab will use actual values.
