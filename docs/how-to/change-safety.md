---
title: change-safety
owner: TBD
sources:
  - docs/how-to/change-safety.md
verified: 7d9fad6
status: stale
---

# Change safety — before and after touching a module

Last reviewed: **2026-11-25**.

This is the working checklist for every feature, patch or refactor. Read it before opening a module and run the closeout section before reporting done.

## Non-negotiable rules

- Plan modularity before writing code. Do not grow a file first and split it later.
- One behavior, one owner. Do not duplicate selection, rendering, planning or tooltip logic between screens.
- Reuse existing components before creating a new one.
- Pure rules stay in `OrderedWork.Core`; RimWorld/UI adapters stay outside.
- Do not add an interface until there is a second implementation, a test fake or a real consumer.
- No per-frame work, logs or disk reads.
- No static `Pawn` or `Thing` retention. Use `ConditionalWeakTable` when retention is unavoidable.
- No raw user-facing strings. Add EN/ES/ES-LatAm keys.
- No `ThingMaker.MakeThing` for weapons just to inspect metadata; `CompUniqueWeapon` can generate pawns and log errors.
- Treat a module as a panel with background, border, padding and its own scroll owner.
- Preserve the current data model unless the task explicitly requires a schema change.
- Extract tunable or repeated numbers and colors into a named metrics class (for example `EquipmentMannequinMetrics`, `EquipmentUiMetrics`). Leave one-off local literals where extraction would make the code less clear.
- **Two-strike rule**: if the same symptom survives two code changes tested in-game, stop iterating. First prove the new build is actually loaded (hash/timestamp/build marker and a full game restart), then reproduce with evidence and inspect the relevant RimWorld assemblies/decompiled APIs and primary sources before a third change. Record the root cause and the verification method in the task log. The mannequin head offset is the reference case: `PawnRenderer.BaseHeadOffsetAt` settled it after the visual nudges failed.

## Before writing

1. Read the current task file, relevant reference docs and the nearest existing implementation.
2. Identify the owning module: Cells, Added, Available, Weapon, Inventory or Metadata.
3. Check whether the behavior already exists:
   - `EquipmentEntry`
   - `EquipmentSet.ExecutionOrder`
   - `EquipmentItemDetails`
   - `UiCard`
   - `UiPanel`
   - `UiScrollPane`
   - `UiFlowGrid`
   - `UiSearchField`
   - `UiRows`
4. Decide the smallest new surface:
   - new partial file for a new screen;
   - new helper only when it has more than one consumer;
   - no new list/state system if `EquipmentEntry` already represents the row.
5. Define data flow before UI:
   - what is persisted;
   - what is derived;
   - what is only visual state;
   - what invalidates caches.
6. Define interaction contract:
   - left click;
   - right click;
   - double click, only if explicitly required;
   - Ctrl/Shift behavior;
   - what happens when context changes.
7. Define failure behavior:
   - missing def;
   - missing set;
   - deleted selected set;
   - no stock;
   - empty local list.
8. For a behavior change, write the RED test first when a deterministic Core test is possible.
9. Forward the allowed edit surfaces to any delegated writer.

## While writing

- New UI module goes in its own partial, not in `Dialog_EquipmentEditor.cs`.
- Use `UiPanel` for module background/border/padding.
- Use `UiCard` for rows and cards; if the card must contain buttons, pass `interactive:false` and handle buttons explicitly.
- Use `UiScrollPane` with a unique owner per pane.
- Scroll gutter is reserved only for actual overflow. Horizontal overflow is compared against the full outer width, not the width already reduced by the vertical bar.
- Content height must include section headers, gaps and the final margin.
- Tooltips are built only for the row under the mouse.
- A visual mode is not a second data model. `weaponPicker`, `inventoryPicker` and cell selection are context, not persistence.
- Selection context changes must reset the other contexts and the corresponding Available source.
- Inventory quantity is persisted in `InventoryTarget.Expected`; quantities are not a parallel list.
- Adding an entry must keep `ExecutionOrder` synchronized. Removing an entry must remove its execution entry and empty rules.
- Deleting a set must leave the editor in a valid unsaved draft, not a dead window.
- A modal prompt must use a real modal window when background input must be blocked.

## Required checks

After the change:

```powershell
pwsh scripts\verify.ps1
```

Also check:

- build 0 warnings / 0 errors;
- all tests pass;
- EN/ES/ES-LatAm key parity;
- no per-frame logs;
- no `Log.Error` caused by the change;
- no `ThingMaker` on the weapon inspection path;
- no duplicate state for the same concept;
- no dead fields, keys, debug settings or temporary logs;
- current docs and test counts are updated;
- links in `docs/` still resolve;
- DLL/Core/Languages copied to the RimWorld installation.

## Manual UI checks

- Open the editor at default and minimum useful size.
- Resize narrow and verify scroll gutters do not overlay content.
- Verify background, border, padding and spacing are consistent.
- Hover every list; verify hover does not change pinned selection.
- Verify click, right-click and double-click contracts.
- Verify context changes: cell → weapon → inventory → cell.
- Verify empty states and deleted selected set.
- Verify tooltip content and translation.
- Verify `Equip now`, pre-work and inventory ordering only when the runtime protocol is ready.

## Closeout

1. Update `odd/tasks/<feature>.md` with what changed, evidence and next step.
2. Update `STATUS.md`, `CHECKLIST.md`, `CHANGELOG.md` if scope changed.
3. Update the relevant reference/how-to docs.
4. Update current test counts and dates.
5. Commit one reviewable work unit with tests and docs.
6. Copy the built DLL, core DLL and Languages.
7. Save a durable memory note.

## Known failure patterns in this project

- Vertical scroll created a phantom horizontal scrollbar because horizontal overflow was measured after reducing the width for the vertical bar.
- Summary rows rendered under the scrollbar because section header height was missing from content height.
- Multiple scroll panes shared one owner and captured each other's input.
- Available stayed in the wrong context because selecting a cell did not reset weapon/inventory context.
- Weapon metadata created `Thing` objects and triggered `CompUniqueWeapon` pawn generation.
- Deleting a set cleared the object without providing a usable unsaved draft.
- `UiCard` consumed button input when a card needed child quantity buttons.
- Inventory grid columns were calculated before reserving the vertical gutter.
- A local list lost names because the global card style was copied without its local-list contract.
- EquipmentEntry/ExecutionOrder was split across a second ordering system before the shared model existed.

## Architecture position

Use a modular monolith with a pure functional core and RimWorld/UI adapters. Full hexagonal ceremony is not justified for a single mod. Extract ports or shared assemblies only when a real second consumer exists, such as the future medicine mod.

## Definition of done

A change is done when build, tests, localization, docs, assets and installation agree, and the user-facing behavior has an explicit test or a documented runtime pending step.
