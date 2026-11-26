# Equipment assignments — reference

Last reviewed: **2026-11-24**.


Persistence split:

```text
PawnWorkOrder
  mandatoryEquipmentSetIds
  emergencyEquipmentSetIds
  principalEquipmentSetIds
  equipmentOverrides

WorkTypeConfig
  EquipmentSetId
```

## Pawn sets

- Mandatory, Emergency and Principal are ordered lists of set ids.
- Duplicate and empty ids are removed during normalization.
- WorkType owns one `EquipmentSetId` globally.
- Pawn assignment does not edit the saved set.

## Overrides

`PawnEquipmentOverride` is absolute per pawn.

Kinds:

- `forced_apparel`: requires body, group, layer and def.
- `primary_equipment`: requires def.
- `inventory`: requires def; `count` may be negative for forbidden.

Overrides are normalized by kind + body/group/layer + def; the last value wins.

## Save behavior

- Fields are additive to `PawnWorkOrder`; old saves load with empty lists.
- No legacy clothing preset migration.
- The pawn Equipment tab manages Mandatory/Emergency/Principal and overrides. The WorkType palette manages the global `EquipmentSetId`.

## WorkType palette

Right-click a drawn WorkType chip in the palette:

- `Assign equipment set...` appears when there is no assignment; `Reassign equipment set...` appears when one exists.
- `Unassign equipment set` appears only when a set is assigned.
- `Create equipment set...` creates a WorkType set, assigns it, and opens the editor.
- The same apparel may appear in different sets. Only duplicate alternatives inside one cell/set are rejected.
- Inventory cards show icon, count and quantity buttons; local inventory rows keep the name.
- `Open editor` is always available; it opens the assigned set, or the general editor when there is none.

A WorkType owns one set. Deleting an equipment set clears every `WorkTypeConfig.EquipmentSetId` that points to it.

Related: `../explanation/clothing-equipment-design.md`, `../how-to/edit-equipment-sets.md`, `../how-to/use-work-control.md`.

## Inventory module

- Starts with a `+` card.
- Clicking `+` puts `Available` in inventory mode with search.
- Items use square cards in a responsive flow grid: many columns when wide, one column when narrow.
- Each inventory card shows icon, top-right count and `+`/`-` controls; the name is tooltip-only.
- Quantity modifiers: normal 1, Ctrl 10, Shift 100.
- Local inventory rows keep the item name, count and quantity controls.
- The inventory grid reserves the vertical scrollbar gutter while calculating columns.
- The inventory module gets a green frame while selected.
- Weapon metadata opens the vanilla InfoCard when no Thing instance exists.
- Inventory accepts any haulable non-corpse item, including reserve weapons.
- Inventory entries participate in `ExecutionOrder`.
- Selecting an inventory entry switches `Added` to Local and shows quantity controls there; drag reorders the inventory execution entries.

## Inventory local list

When inventory is selected, `Added → Local` lists inventory entries with `+` / `-` controls and drag reordering. Global remains the full execution order.
## Added scopes

The `Added` module has `Global` and `Local` modes and its own search.

- `Global` lists ordered execution entries: apparel cells, the primary weapon and inventory targets. Each row shows its display name, `#N` and count.
- A single global click selects the entry and switches `Added` to Local; `Available` follows the selected context. Exactly one context (cell, weapon or inventory) is active; selecting another clears the previous one.
- Candidate cards and local rows share `Dialog_EquipmentEditor.Rows.cs`; the local row keeps the name, order and drag handle, and callers draw quantity buttons or match markers.
- Adding apparel with no cell selected selects the first footprint cell in layout order, switches to its tab and previews the footprint.
- Footprints keep direct coverage for placement and summary; the interfering groups are blocked-cell hints for the preview and tabs. Compatibility uses `ApparelUtility.CanWearTogether`, so a scarf and cap that are naturally compatible do not false-conflict.
- Cell colors come from the effective plan and are never replaced by the selection fill: green = the primary piece is equipped, blue = a valid fallback alternative is equipped, yellow = blocking/interference space reserved by a selected piece, red = a piece tried to use the cell and could not. Selection is a green outline.
- Yellow is a hard reservation: several selected pieces may reserve the same cell, but no other piece may occupy it. If a later piece tries to occupy a reserved cell it fails and the cell stays yellow; if a higher-priority piece occupies the cell first, the piece that needed it free is evaluated later and fails.
- Precedence: green/blue are terminal (a winner's cell is never overwritten); yellow is a hard reservation (a failed invasion does not turn it red); red is only written on the failed rule's own cell, never on a green, blue or yellow cell. A later piece that fits or reserves a red cell turns it green/blue or yellow.
- Red is a failure marker, not a hard block: a later piece may occupy a red cell (green/blue) or reserve it (yellow). Only green/blue cells are unavailable to new placements or reservations; yellow cells can be reserved but not occupied.
- Conflict marking is deferred until every alternative in the rule fails, and it marks only that rule's cell. A same-rule fallback (blue) is born before red is written; the failed piece's state is derived from its own cells.
- Evaluation reads a candidate's direct cells as: yellow (reserved, cannot occupy), green/blue (occupied, cannot occupy or reserve), red/gray (can occupy). Its blocked cells may stack on yellow or red, never on green/blue.
- Piece states are derived, not stored in the grid: green = equipped primary; blue = equipped fallback or not equipped but all its direct cells are green/blue; red = not equipped and at least one direct cell is not green/blue. Blue pieces reserve their yellow cells internally but do not paint them; only green pieces paint yellow.
- The editor header shows `Set ready` when every cell rule is green/blue, or `Holes: N` with a tooltip naming the cell, the piece that wanted it and the blocker. That is the authoritative answer to “can this set be assembled?”.
- Available candidates use the same left state strip: green = can be added as a primary in the current state, blue = would be a fallback or is fully covered, red = a required cell/reservation or a selected piece conflicts. The tooltip names the outcome. The check is computed from the cached effective plan and does not rebuild it.
- Every rule with two or more alternatives shows a blue count badge; this is the persistent signal for valid alternatives when the cell itself is already green.
- Selecting a conflict cell keeps the red fill and draws the blocker's icon in the corner, so the cause is visible without hovering; hovering still lists the blocker in the tooltip.
- The editor plan and the real equip share `EquipmentResolver`: the editor builds a Principal preview set from the open set and maps the resolver's selections and per-cell states, so the summary, colors and equipped gear cannot diverge.
- The resolver walks cells in `EquipmentSet.ExecutionOrder` (falling back to layout order), enforces `ApparelUtility.CanWearTogether` and tries each cell's alternatives in priority order; the first compatible one wins. The plan is rebuilt only when the set changes, not during drawing.
- Dragging a piece in the global execution order moves all its cells together; dragging a cell inside its own group reorders that cell only.
- Hovering Local, Global or Available temporarily hides the persistent colors and shows only the affected cells of the hovered piece. Right-click a cell to remove the piece from every cell it occupies, with a confirmation.
- Double-click is not a scope action in Global.
- Right-click an apparel row removes the cell and shared apparel; right-click a weapon/inventory row removes that entry after confirmation.
- `Group` reorders cells by primary apparel, keeping the first occurrence as the group anchor and preserving order inside each group.
- Dragging a global row changes `EquipmentSet.ExecutionOrder`, which is the dressing order, the `#N` source and the resolver's first-wins order. Apparel Cell order is kept synchronized when cells are added or removed.
- `Local` lists one cell editably; with multiple cells it shows grouped cell blocks in `EquipmentSet.ExecutionOrder` order with the same `#N` as Global, local priority inside each block, and clicking a block focuses that cell. Dragging a block header reorders that cell's execution entry.
- `EquipmentSet.Cells` is layout only; `ExecutionOrder` is the single selection/dressing order, and `CellAlternative.Priority` is the priority inside one cell.
- Shift-click selects multiple global rows; hover marks the row in green without changing selection.

## Overrides view

The Equipment tab's Overrides view lists the current pawn's equipment overrides. Right-click a row to remove it; Clear all removes every equipment override. Switching pawns resets the equipment tab state, so the list always belongs to the visible pawn.

The plan builder and the current-gear badges share `EquipmentOverridesMapper` and `EquipmentPlanBuilder`; there is no second override mapping path.

## Editor grouping

The equipment editor uses raw apparel layers as tabs, in vanilla draw order:

```text
OnSkin  skin
Middle  middle
Shell   outer
Belt    utility
Overhead headgear
EyeCover eyes
```

Modded layers are grouped in the `Other` tab; they are not folded into invented Body/Head/Accessory groups.

Rows are `BodyPartGroupDef` values. A row contains the cells for that body-part group within the selected layer.
- Each cell shows `#N` (execution order) top-left; the alternatives count appears bottom-left only from 2 onward.
## Editor layout pass

- Header: set-name button loads; `New set...` creates an empty set; Save/Save As unchanged.
- Body: `Cells / Added / Available` in 4:3:3 columns with 8px gaps.
- Each module has its own established background color and 6px inner padding via `UiPanel`.
- Metadata sits below the three modules.
- The editor window is 5% shorter at its maximum height.
- Scroll tracks are reserved only when content actually overflows; short lists keep the full module width.
- The cells panel has horizontal scrolling; Added and Available have horizontal scrolling when squeezed.
- The cell grid uses a dynamic cell size to fit its 4/3 column.
- Configured cells show the first apparel icon, `#N` order badge and local count badge; `#N` follows `EquipmentSet.Cells` order, the same order used for dressing.
- Summary and Added Global rows derive their height from the text line height instead of squeezing into a fixed card.
- Empty cells show body part + official layer in tiny ellipsized text; only the hovered cell dim-highlights and the selected cell stays green.
- Empty-cell tooltips include body part · layer, the empty state and the available click actions.
- Cell rows use a subtle zebra background.
- Hovering a footprint highlights affected tabs when the target cell is in another layer tab.
- A body-level vertical scroll appears only when the editor is squeezed below the minimum module height.
## Weapon / Tool slot

The editor has one large primary-equipment card below the cell grid.

- Reads and writes `EquipmentSet.PrimaryEquipmentDefName`.
- Left-click the card opens primary-equipment candidates in `Available`.
- Right-click the card clears the slot.
- Candidates are `ThingDef.equipmentType == Primary` items; click or right-click adds an alternative.
- The weapon slot is selected in the cell module; `Agregados Local` lists its ordered alternatives.
- Execution tries the first available weapon and stops after one succeeds.
- Clicking another apparel cell or toggling the weapon card leaves the weapon picker.
- The local weapon list is the shared `Added → Local` list, using one name row per alternative.
- The card tooltip shows range, damage, penetration, burst, warmup, cooldown, accuracy, and melee tool values.
- Two-column dual-wield rendering is a future adapter; the model stores one ordered primary slot list.
