---
title: Equipment assignments — reference
owner: TBD
sources:
  - Source/Services/Equipment*.cs
verified: 7d9fad6
status: stale
---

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
- The **assignment role is authoritative** when the plan is built. A set saved
  as Default but assigned to Mandatory resolves as Mandatory; a set assigned to
  Emergency resolves as Emergency while the pawn is drafted. WorkType already
  used this rule.
- The UI label for the stored `Principal` role is **Default**. The persisted
  role value and save schema are unchanged.

## Primary reserve switch

Each tag with a primary weapon may expose a per-tag switch:

```text
Reserve primary when a higher primary exists
```

When on and another tag wins the hand primary, this tag contributes one
inventory target for its primary/first entry. When off, it contributes no
reserve. Secondary alternatives never contribute a reserve. The default for
the switch is still open; the player must be able to see whether the tag is
reserving an item.

## Tag status

The pawn set list shows a read-only status next to each assigned tag:

- **Complete** — every desired direct cell of the tag is worn with a matching
  piece, including primary, secondary or alternative choices.
- **Contributing** — at least one desired cell is worn with a matching piece,
  but not all of them.
- **Pending** — the piece is planned/expected, but the pawn has not put it on
  yet. The row is blue while pending.
- **Paused** — the function is not currently active (for example an Emergency
  tag outside draft). The row is blue but labeled Paused, not Pending. A foreign
  plan selection from another tag does not create Pending.
- **Inactive** — no desired cell is worn and no matching piece is pending.

A tag is measured per desired direct apparel cell. A cell is satisfied only
when the pawn is actually wearing an item whose DefName is one of that cell's
alternatives (primary, secondary or alternative). An occupied cell with a
different Def does not satisfy it. No quality, durability or plan-selection
match is required. A cell claimed by a higher function is blocked; Pending and
Paused only appear while at least one desired cell is still open. Blocked/yellow
cells can leave a tag incomplete when no alternative avoids the block. The floor/view status is read from actual worn
apparel; the editor preview may still use the resolved plan because it has no
pawn. Blue remains editor-only for alternatives and is not an equip state; the
pending row uses blue as a status color.

### Shared tags

Two active tags may request the same Def for the same cell. The resolver keeps
one owner (EquipmentSelection.SetId). The other tag must not be marked
Inactive merely because it did not own the selection.

Proposed shared status:

`	ext
Owner complete   = selected item belongs to this tag
Shared complete  = selected item matches this tag's alternative for that cell
                 and all other desired cells are covered
Shared contrib.  = some desired cells match, but not all
Inactive         = no desired cell matches a selected Def
`

The higher-priority tag owns the item; lower tags may show Shared. This is a
status/attribution change, not a resolver-priority change. Removing a shared
tag must not remove an item owned by another tag.

## Overrides

`PawnEquipmentOverride` is absolute per pawn.

Kinds:

- `forced_apparel`: requires body, group, layer and def.
- `primary_equipment`: requires def.
- `inventory`: requires def; `count` may be negative for forbidden.

Overrides are normalized by kind + body/group/layer + def; the last value wins.

## Pawn Equipment workspace

- The tab shows the actual pawn portrait, weight/carrying, active WorkType/set and worn/forced/plan counts as a compact header.
- The workspace is three columns: **Cells** over **Weapons & equipables** on the left; **Addable** over **Summary** in the middle; **Sets** full-height on the right.
- **Cells** is a read-only layer/body grid grouped with the editor's `OnSkin`/`Middle`/`Shell`/`Belt`/`Overhead`/`EyeCover`/`Other` tabs; the layer selector is a combo float. The worn item icon comes from `pawn.apparel.WornApparel`; the plan color and blocker come from the shared resolver. The tooltip names `Worn` and `Planned` when they differ. Click selects one cell, Shift/Ctrl toggles cells, and the selected cells filter Addable.
- **Weapons & equipables** shows the current primary weapon and inventory. Clicking the primary row filters Addable to available map primary weapons. The material picker lists every material in the game (not only map materials) and narrows the weapon list.
- **Addable** shows map apparel and primary weapons when nothing is selected. Cell selection filters apparel; primary selection filters weapons. It lists only spawned, unforbidden, reachable copies with quality/stuff/durability. Clicking queues a vanilla `Wear` or `Equip` job for that exact copy; blocked candidates are warning-colored and non-interactive.
- **Summary** renders the currently worn apparel's equipped offsets and special comp features only. It does not use the plan, weight or body-group coverage; Cells owns body coverage.
- Set role lists show assigned sets only with zebra rows and read/handle tooltips. `+` opens a searchable set picker; drag reorders; right-click removes. `Job` appears only when the active WorkType has a global set. `Equip now` builds the plan from every assigned role, not the selected set.
- The metadata detail panel and the separate worn-apparel list were removed from this tab; the editor keeps the metadata panel.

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
- A WorkType with an assigned set shows a clothing icon on its palette chip and drag card; the palette tooltip adds `Equipment: <set name>`. The icon is read-only (`Apparel_Duster` icon, with Tribal/Pants fallback).

A WorkType owns one set. Deleting an equipment set clears every `WorkTypeConfig.EquipmentSetId` that points to it.

Related: `../explanation/clothing-equipment-design.md`, `../how-to/edit-equipment-sets.md`, `../how-to/use-work-control.md`.

## Inventory module

- Starts with a `+` card.
- Clicking `+` puts `Available` in inventory mode with search.
- Items use square cards in a responsive flow grid: many columns when wide, one column when narrow.
- Each inventory card shows icon, top-right count and `+`/`-` controls; the name is tooltip-only.
- Quantity modifiers: normal x1, Shift x10, Ctrl x100, Ctrl+Shift x1000.
- Local inventory rows keep the item name, count and quantity controls.
- The inventory grid reserves the vertical scrollbar gutter while calculating columns.
- The inventory module gets a green frame while selected.
- Weapon metadata opens the vanilla InfoCard when no Thing instance exists.
- Inventory accepts any haulable non-corpse item, including reserve weapons.
- Inventory cards render in `ExecutionOrder`; dragging a card or a `Local` row shows a ghost preview and commits the same execution-entry move on drop; a plain card click opens `Local`.
- Set saves/deletes increment `EquipmentSetStore.Version`; the pawn tab invalidates its set and plan caches when it changes.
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
- Cell colors come from the effective plan and are never replaced by the selection fill: green = the primary piece is equipped, blue = a valid fallback alternative is equipped, yellow = blocking/interference space reserved by a selected piece, gray = free or a hole. There is no red. Selection is a green outline.
- Yellow is a hard reservation: several selected pieces may reserve the same cell, but no other piece may occupy it. If a later piece tries to occupy a reserved cell it fails and the cell stays yellow; if a higher-priority piece occupies the cell first, the piece that needed it free is evaluated later and fails.
- Green/blue are terminal: a winner's cell is never overwritten. Yellow is a hard reservation; a hole is only a rule that produced no selected piece. A later piece may fill a hole or reserve it.
- A rule that cannot place any alternative marks only its own cell as a hole. Conflict marking is deferred until every alternative fails, so a same-rule fallback (blue) is born before the hole is written. The failed piece is still a valid alternative (blue), not an error.
- Evaluation reads a candidate's direct cells as: yellow (reserved, cannot occupy), green/blue (occupied, cannot occupy or reserve), hole/gray (can occupy). Its blocked cells may stack on yellow or hole cells, never on green/blue.
- Piece states are derived: green = equipped primary; blue = any alternative with a footprint (selected fallback, covered piece, or a piece behind a higher-priority one); gray = no footprint. Blue pieces reserve their yellow cells internally but do not paint them; only green pieces paint yellow.
- The editor header shows `Set ready` when every cell rule is green/blue, or `Holes: N` with a tooltip naming the cell, the piece that wanted it and the blocker. That is the authoritative answer to “can this set be assembled?”. Hole cells are neutral gray, not red, so unfilled cells that are expected to stay empty do not add visual noise.
- The main icon of a cell or Global row is always the local first (primary). Blue cells/rows keep that main icon and show the substitute in the corner; yellow cells keep the main icon and show the reserver in the corner. This keeps the sprite stable during drag and still makes the actual outcome clear.
- Available candidates use the same left state strip: green = can be added as a primary in the current state, blue = would be a fallback or is covered, yellow = blocked by an occupied/reserved cell or an incompatible piece, gray = no footprint. Blue rows show the dominating primary icon; yellow rows show the blocker icon; the tooltip names it. The check is computed from the cached effective plan and does not rebuild it.
- Every rule with two or more alternatives shows a blue count badge; this is the persistent signal for valid alternatives when the cell itself is already green.
- The editor plan and the real equip share `EquipmentResolver`: the editor builds a Principal preview set from the open set and maps the resolver's selections and per-cell states, so the summary, colors and equipped gear cannot diverge.
- The resolver walks cells in `EquipmentSet.ExecutionOrder` (falling back to layout order), enforces `ApparelUtility.CanWearTogether` and tries each cell's alternatives in priority order; the first compatible one wins. The plan is rebuilt only when the set changes, not during drawing.
- Dragging a piece in the global execution order moves all its cells together; dragging a cell inside its own group reorders that cell only.
- Hovering Local, Global or Available temporarily hides the persistent colors and shows only the affected cells of the hovered piece. Right-click a cell to remove the piece from every cell it occupies, with a confirmation.
- Double-click is not a scope action in Global.
- Right-click an apparel row removes the cell and shared apparel; right-click a weapon/inventory row removes that entry after confirmation.
- `Group` reorders cells by primary apparel, keeping the first occurrence as the group anchor and preserving order inside each group.
- Dragging a global row changes `EquipmentSet.ExecutionOrder`, which is the dressing order, the `#N` source and the resolver's first-wins order. Apparel Cell order is kept synchronized when cells are added or removed.
- Plain cell click selects one cell; Shift or Ctrl toggles a cell in the multi-selection; clicking the only selected cell keeps it. `Local` lists one cell editably; with multiple cells it shows grouped blocks in `EquipmentSet.ExecutionOrder` order with the same `#N` as Global and local priority inside each block. Clicking a block header or row only updates metadata and keeps the multi-selection; dragging a block header moves that cell, and dragging an alternative inside a block reorders that cell's local priority.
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
- Configured cells show the first apparel icon, `#N` order badge and local count badge; `#N` follows `EquipmentSet.ExecutionOrder`, the same order used for dressing.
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
