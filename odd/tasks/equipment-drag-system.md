# Ordered Work — unified drag system

Branch: `feat/equipment-v1`
Reference implementation: Work Control palette/lane drag (`WorkControlInteraction`,
`WorkTypePaletteView.DrawDragCard`, `DrawGhostSlot`).
Status: design agreed; implementation starts with D1.

## Specs

- S1: One `UiDragSession` per dialog/window. No surface owns its own independent
  mouse-drag state.
- S2: `MouseDown` only arms. The session becomes active after a small movement
  threshold; a click never arms a move for the next click.
- S3: A drag has one source `(surface, key, index)` and one target
  `(surface, key, index)`. The target survives until commit/cancel.
- S4: Commit happens exactly once on `MouseUp`; no reorder occurs while the
  pointer moves. Dropping without a valid target cancels.
- S5: Visual primitives are shared:
  - `FloatingGhost`: icon/name under the pointer;
  - `DropSlotGhost`: translucent destination slot;
  - `Both`: preferred for reorderable lists.
- S6: The owning surface controls hover/selected/invalid styling. The session
  exposes source/target state; surfaces draw the shape (card, cell, chip, row).
- S7: Buttons, `+/-`, remove controls and open FloatMenus never begin a drag.
- S8: While armed/active, the parent `Window.draggable` is false. It returns to
  true on empty background after release. The parent may still be dragged from
  empty space when no session is armed.
- S9: The active surface registers its scroll viewport with the session. Near
  the top/bottom edge, the session scrolls that viewport without requiring the
  mouse wheel.
- S10: A surface adapter supplies only geometry and ordering:
  `RectOf`, `TryGetTarget`, `IsOverControl`, `DrawTarget`, `Commit`.
- S11: Work Control remains the behavioral reference; it migrates only after
  the equipment surfaces are stable.

## Tasks

### D1 — Session core (no visual migration)

- D1.1 Add `UiDragSession`, `UiDragSource`, `UiDragTarget` and
  `UiDragVisualMode`.
- D1.2 Add `UiDragGhost` with floating, slot and both modes.
- D1.3 Add `UiDragAutoScroll` with a bound viewport and clamped delta.
- D1.4 Add pure tests for arm/threshold/target/commit/cancel and no-button
  cleanup.
- D1.5 Add a small `DragSurface` registration contract so callers never share
  raw keys.

### D2 — Pilot: Added Global

- D2.1 Migrate Added Global only.
- D2.2 Use `MoveExecutionGroup` as the commit.
- D2.3 Verify click/select, right-click remove and hover preview are unchanged.
- D2.4 Verify parent window and scroll do not steal the pointer.

### D3 — Editor surfaces

- D3.1 Added Local cells and alternatives.
- D3.2 Inventory cards and Inventory Local.
- D3.3 Editor cell priority/execution moves.
- D3.4 Add the Work-Control-style physical insertion gap using `UiDragTarget.Before`.
- D3.5 Remove the old `dragLayout`/surface fields from the editor.

### D4 — Required inventory

- D4.1 Migrate Required card order to the session.
- D4.2 Commit `PawnWorkOrder.inventoryOrder` only on drop.
- D4.3 Keep the set/override target merge and zero-target visibility.

### D5 — Work Control and remaining lists

- D5.1 Migrate `UiDragList` callers to the session.
- D5.2 Keep palette-to-lane drop, held card and ghost slot behavior.
- D5.3 Remove duplicate drag state from `WorkControlInteraction` only after
  parity tests/manual matrix.

## Test matrix

- click on card: no ghost, no order change;
- click on `+/-` or remove: no drag;
- drag within the same card: no target/order change;
- drag to another card: exactly one commit;
- drag outside a target: cancel;
- drag with scroll offset: correct target;
- drag near viewport edge: auto-scroll;
- drag from a module: parent window does not move;
- drag from empty background: parent window does move;
- right-click menu: unaffected.

## Log

- L1: Design captured after Work Control comparison. One session, two visual
  primitives, surface adapters; parent drag temporary and scroll autonomous.
  No code changed yet.
- L2: D1 core and D2 pilot implemented. Added UiDragSession, UiDragSource/Target, UiDragGhost (floating/slot primitives) and migrated Added → Global to the session (preview + drop, no immediate shuffle). Build 0/0, tests 79/79, localization 0/0. Other surfaces remain on old state until D3/D4.
- L3: D2 pilot tightened. UiDragSession now cancels on every new MouseDown and when the mouse is no longer held; Added Global draws a target slot via UiDragGhost.DrawSlot; scope changes cancel the session. Installed 8A453D9B; build 0/0, tests 79/79.
- L4: D2 drop fallback. Added Global now recomputes a missing target index from the target key and falls back to MoveExecutionEntry when a group move is not applicable. Installed 8351B5A3; build 0/0, tests 79/79.
- L5: Added temporary diagnostic logs to UiDragSession (begin/hover/drop/cancel) and the Added Global drop handler. This is intentional experimental instrumentation; remove it once D2 is confirmed. Installed DED5BA2; build 0/0, tests 79/79.
- L6: Drop diagnosis. The log showed egin + hover but no drop; the session was being cleared before commit. Removed the !Input.GetMouseButton(0) cancel path and made Hover activate the session when the target differs. Installed 69AB7463; build 0/0, tests 79/79.
- L7: Added insertion-side awareness for list drops. UiDragTarget.Before is derived from the row midpoint; Added Global draws an insertion marker above/below the target and adjusts the drop index accordingly. Installed 6CCB0E51; build 0/0, tests 79/79.
- L8: D3 inventory migration. Inventory cards and Inventory Local now use quipmentDrag (surface inventory-card/inventory-local), target highlighting, single drop commit and shared ghost; old card drag fields removed. Added-local and alternatives remain legacy. Installed 65ED7AA3; build 0/0, tests 79/79.
- L9: Inventory Local now carries Before from the row midpoint, draws an insertion line, and adjusts the drop index. Inventory cards keep target-card highlighting (grid has no before/after line). Installed F8933B2A; build 0/0, tests 79/79.
- L10: D3 weapon alternatives migrated to quipmentDrag (dded-local-weapon), with above/below insertion, target highlight and MovePrimaryAlternative commit. Cell/grouped alternatives remain legacy. Installed 3598D262; build 0/0, tests 79/79.
- L11: D3 cell alternatives migrated to quipmentDrag (dded-local-cell) with insertion side and MoveAlternativeInSelection; grouped alternatives remain legacy. Installed E51B883E; build 0/0, tests 79/79.
- L12: D3 grouped alternatives migrated to quipmentDrag (dded-local-group / grouped header). Remaining D3 work is the physical insertion gap and final legacy field cleanup. Installed FDC619B6; build 0/0, tests 79/79.
- L13: D3 final surface migration/cleanup. Cell/group alternatives use the shared session; old dragSurface/dragEntryKey/dragAdded* state removed. Added Global now reserves a real empty slot at the insertion point; other lists still use the insertion line. Installed 5C9B5E19; build 0/0, tests 79/79.
- L14: Apparel drag indicator preference. Added quipmentApparelDragGap mod setting (gap vs line), corrected VisualIndex so the gap is placed at the hovered insertion point, and changed the slot fill to dark/gray with a light border. Installed 61931350; build 0/0, tests 79/79.
- L15: Apparel gap preference extended to Inventory Local and Added Local Weapon/Cell; each row list now reserves a slot when enabled and uses the line when disabled. Grouped headers/rows still use lines. Installed A51070BC; build 0/0, tests 79/79.
- L16: Fixed gap/line coexistence: VisualIndex is now assigned in Inventory Local and Added Local Weapon/Cell, and insertion lines are suppressed when the gap setting is on. Target-row highlighting is also suppressed in gap mode; hover remains. Installed 43FAED6C; build 0/0, tests 79/79.
- L17: D3 grouped gap. Grouped alternatives now use VisualIndex, reserve a slot per group when gap is enabled, and suppress line/target highlight in gap mode. This closes the D3 list surfaces. Installed 5608E5A7; build 0/0, tests 79/79.
- L18: D4 Required migrated to equiredInventoryDrag (UiDragSession): card target, floating ghost, update/complete on drop, scroll lock and parent suppression. Old required drag fields removed. Built 9640CC19; copy pending because RimWorld (PID 21228) holds the DLL.
- L19: Replace-badge fix. Cell/row substitute badges now appear whenever the resolved piece differs from the rule primary, including Direct/cross-set choices; Interference still takes priority. Build 0/0, tests 79/79.
- L20: D4 card drag polished. Required/Inventory cards now draw a vertical left/right insertion marker, and stale sessions clear on Repaint when the mouse button is no longer held (small drags no longer leave a floating ghost). Installed 887E35FA; build 0/0, tests 79/79.
- L21: Event-only cleanup. Removed Repaint/Input polling from editor/Required drags; MouseUp completes/cancels, MouseDown clears stale state, and close requests cancel the session. Installed 32447502; build 0/0, tests 79/79.
- L22: Required card drop now uses the insertion side instead of the target card key; session activation is gated by the 12 px threshold and a valid target, and MouseUp commits at the top-level before drawing. Installed DB77C73B; build 0/0, tests 79/79.
- L23: Drag threshold now derives from the source rect (UiDragMetrics.ThresholdFor, 22% of the smaller side, clamped 6–16). No fixed screen-pixel constant in the session. Installed 1B82BA1A; build 0/0, tests 79/79.
- L24: Drag activation is now target-gated: movement alone never sets Active, so a small drag or same-cell release cannot create a ghost/line; a valid different target is required. Required drop uses the top-level MouseUp commit. Build 0/0, tests 79/79; install pending because RimWorld PID 15096 holds the DLL.
- L25: Inspected Required dispatcher. The missing CompleteExpectedDrag(order) on MouseUp meant the session never committed/cancelled in Required, leaving the ghost and blocking reorder. Added it at the dispatcher before drawing; editor completion also moved ahead of drawing. Installed 4B58AE1A; build 0/0, tests 79/79.
- L26: Required rolled back to the D3 (d199ab7) interaction and rebuilt with a pending candidate: MouseDown only stores a candidate, ghost/source begin only when entering a different card, returning to the source cancels, and MouseUp clears all state. Installed 1E4D2110; build 0/0, tests 79/79.
- L27: Editor context isolation. Global/Local selection cancels the session, completion runs before drawing, and a drag cannot target a different surface. Required uses pending candidate. Installed 409173F3; build 0/0, tests 79/79.
- L28: Pending-source core. UiDragSession.Begin now stores only a pending candidate; Source/Active/Ghost are created only after a different target passes the threshold. This applies to editor cards/Added surfaces as well as Required. Installed 21BA7FC8; build 0/0, tests 79/79.
- L29: Global interaction split: single click selects metadata, double-click enters Local, right-click keeps its menu. Drag is still pending-source; context changes cancel it. Installed 855A269B; build 0/0, tests 79/79.
- L30: Diagnostic build: UiDragSession logs pending/activate/complete/cancel and the editor logs MouseDown/MouseUp/global clicks. Required remains pending-candidate. Installed ACCE6C89; build 0/0, tests 79/79.
- L31: Log evidence showed pending→click→activate without a timely complete, and move=False even when committed. Editor click handling moved to MouseUp; top-level Complete now runs before drawing, and global click is suppressed after a real drop. Installed 4AA49480; build 0/0, tests 79/79.
- L32: Global double-click now uses UiCard.Draw's click result (no MouseUp type dependency), and the floating ghost uses a screen mouse position captured at the start of the window. move=False logging now includes source/target indices. Installed 137F0D01; build 0/0, tests 79/79.
## Debugging law

- First diagnosis may be visual/log-light.
- On the second failure of the same issue, stop patching: inspect the API, the web/known behavior and the code from the relevant entry point.
- Add temporary structured logs for the failing path before changing behavior again.
- Remove those logs only after the path is confirmed.
- L33: Added Global insertion side now defaults by drag direction: dragging down places after the target, dragging up before it. This avoids the adjacent-row no-op from the log (srcIdx=0,tgtIdx=1,before=true). Installed  CFA6A46; build 0/0, tests 79/79.
- L34: Ghost body now draws even when the source icon is null; direction-based insertion remains. The next run should show whether the floating ghost follows dragMouse and whether move becomes true. Installed BF351842; build 0/0, tests 79/79.
- L35: Ghost coordinate fixed with Verse.UI.MousePositionOnUI; Added Global direction insertion remains. Runtime still needs confirmation. Installed B0C4F815; build 0/0, tests 79/79.
- L36: Heavy review pause point. Reverted ghost coordinates to Event.current.mousePosition; Added/local lists are line-only until the interaction stabilizes. Verse.UI.MousePositionOnUI is not the UI drawing coordinate used by the row rectangles. Installed F62A7BEF; build 0/0, tests 79/79.