---
title: validate-equipment-runtime
owner: TBD
sources:
  - docs/how-to/validate-equipment-runtime.md
verified: 7d9fad6
status: stale
---

# Validate Equipment in game

Last reviewed: **2026-11-24**.

Use a disposable colony. Back up the save before starting.

## Goal

Confirm the behaviors that automated tests cannot execute:

- Harmony pre-work;
- dress cancellation;
- `TakeInventory`;
- Equipment gizmo;
- WorkType palette;
- Equipment overrides;
- pawn Cells/Addable workspace and direct exact-copy equip;
- old-save loading after clothing removal.

Do not mark a check as passed without observing the result and the relevant log line.

## Setup

1. Enable Developer mode.
2. Create or load a disposable colony with at least two colonists.
3. Give the colony one worktable and some apparel/equipment stock.
4. Open `Player.log` and keep it available.
5. Enable `Ordered Work > Diagnostics > Equipment` if the setting exists.

Expected log prefixes:

```text
[Ordered Work] Equip now
[Ordered Work] Pre-work dressing
[Ordered Work] Dress process cancelled
[Ordered Work] Equipment badge plan failed
[Ordered Work] Pre-work dressing failed
```

## A. Equipment tab workspace and overrides

- [x] Open a colonist's Equipment tab.
- [ ] Confirm the compact header shows portrait, weight, carrying, active WorkType/set and worn/forced/plan counts; there is no separate worn-apparel list.
- [ ] Confirm the three-column layout: Cells/Weapons | Addable/Summary | Sets, with framed backgrounds and no overlap.
- [ ] Confirm **Cells** shows the worn icon and plan colors; hover a cell and check `Worn`/`Planned` in the tooltip.
- [ ] Switch the layer combo; select one cell and Shift/Ctrl-select another.
- [ ] With no cell selected, confirm **Addable** lists apparel and weapons; select a cell and confirm it filters apparel; click the primary weapon row and confirm it filters weapons; pick a material and confirm the list narrows.
- [ ] Click an available Addable apparel row; confirm a `Wear` job. Click a weapon row; confirm an `Equip` job.
- [ ] Confirm **Summary** shows actual worn armor/features/body groups and no weight row.
- [ ] Confirm set role lists show assigned sets only with zebra rows and read/handle tooltips; `+` assigns, drag reorders, right-click removes.
- [ ] Confirm `Job` appears only when the active WorkType has a global set.
- [ ] Confirm `Equip now` uses all assigned roles, not the selected set.
- [ ] Select another colonist; confirm the previous cell/addable selection and caches are gone.
- [ ] Open `Overrides`; confirm it lists the current pawn's equipment overrides.
- [ ] Add an override.
- [ ] Right-click the override; confirm it disappears and the plan refreshes.
- [ ] Use `Clear all overrides`.
- [ ] Switch pawn and return; confirm the list belongs to the visible pawn.

## B. Equipment sets

- [ ] Create a set.
- [ ] Add and remove an apparel alternative.
- [ ] Save it; reopen it; confirm identity and content.
- [ ] Save As; confirm a new id and name.
- [ ] `Close` with dirty changes; confirm Save/Discard/Cancel.
- [ ] Reassign a WorkType to another set.
- [ ] Unassign the WorkType.
- [ ] Open the editor from the WorkType palette.

## C. Equip now and search

- [ ] `Equip now` with the default radius.
- [ ] Repeat with radius 100, radius 200 and whole map.
- [ ] Confirm apparel is worn before primary equipment.
- [ ] Confirm inventory is taken after apparel/primary.
- [ ] Remove an alternative and confirm `Equip now` uses the next available alternative.
- [ ] Set a mandatory set with no available item; confirm the log names uncovered cells.

## D. Pre-work

- [ ] Assign a set to a WorkType in the allowlist.
- [ ] Make sure the pawn has an allowlisted job and no full set worn.
- [ ] Confirm the queue order:

```text
[dress jobs] [existing queued jobs] [original work]
```

- [ ] Confirm the original work still starts afterward.
- [ ] Confirm no pre-work runs for hauling, cleaning, forced jobs, drafted pawns or mental states.

## E. Cancellation

- [ ] While a dress job is running, interrupt it with a forced or optional interruption.
- [ ] Confirm remaining dress jobs are removed.
- [ ] Confirm the original work stays queued.
- [ ] Confirm there is no re-add loop and no duplicate original job.
- [ ] Check for `Dress process cancelled` in the log.

## F. Inventory

- [ ] Add an inventory target to a set.
- [ ] Confirm existing carried count is subtracted.
- [ ] Confirm only the remainder is taken.
- [ ] Interrupt the inventory job; confirm it does not break the earlier apparel/equipment jobs.

## G. Save/load and legacy

- [ ] Save and reload.
- [ ] Confirm assignments, overrides, WorkType links and sets persist.
- [ ] Load an old save that still has clothing fields; confirm it loads and clothing data is ignored.
- [ ] Confirm no missing-key or null-reference exception appears in `Player.log`.

## Report format

For every failure, record:

```text
Case:
Expected:
Actual:
Steps:
Pawn:
WorkType:
Set:
Log lines:
```

Do not patch based on a single ambiguous observation. Reproduce once, then fix the smallest proven cause.
