# Ordered Work — Current Status

Version: `0.3.0-alpha.338`
Last updated: **2026-11-25**
Automated state: build **0 warnings / 0 errors**, tests **76/76**, localization **0 errors / 0 warnings**.

## Implemented

- Profile-backed WorkType and WorkGiver ordering, split/merge/order editing, hidden WorkTypes and reference restore.
- Per-pawn Work Control with selection, filters, drag/drop, recommendations and active-WorkType indication.
- Schedule presets, hourly focus overlays and zone policy.
- Equipment sets with neutral editor, body/head/accessory/cape/exosuit/other tabs, metadata and source icons.
- Pawn Equipment tab with current gear, role assignment, drag order, overrides and metadata.
- WorkType palette equipment assignment: Assign/Reassign, Unassign, Create, Open editor.
- Equipment execution: `Equip now`, availability-based coverage repair, vanilla `Wear`/`Equip`, ordered inventory, search radius and whole-map override.
- Pre-work dressing through `StartJob` and cancellation through `EndCurrentJob`.
- Single `EquipmentOverridesMapper`; UI badges and execution share `EquipmentPlanBuilder`.
- Catalog and equipment-set caches with explicit invalidation.
- Honest nullable `GetEntry`/`GetOrCreateEntry`, no normalize-on-read.
- Work Control lane cache uses a weak pawn table; `manualMaxCache` is tick-scoped.
- Legacy clothing code, fields, tests and keys removed.
- Debug palette stress-test setting and synthetic WorkTypes removed.
- Inventory editor with card grid, add/remove, quantity controls and search.
- Expected weight summary (approximate, non-blocking) with over-capacity warning; neutral editor uses a baseline colono reference.
- Metadata summary and detail separated into framed panels (40/60); expected-weight row is single-line.
- Detail sections per item type with quality/material preview selectors (StatRequest, no weapon Thing).
- Compare gated by pin, fixed blue previous-pin target; zebra detail/material rows; info card inherits preview material/quality.
- Removed the legacy `scheduleWorkOverrides` migration and model.
- Renamed `PawnWorkOrder.order` to `workTypeOrder` (policy schema 4).
- Shared candidate-card and local-row renderer (<code>Dialog_EquipmentEditor.Rows.cs</code>).
- Detail shows equipped stat offsets; adding apparel without a cell selects the first footprint cell and its tab.
- Compare panes: blue target left, current selection right; values colored yellow/green/red. Hover preview border artifact fixed.
- Summary rebuilt around the effective plan: total weight + stat offsets first, then body-part groups with per-piece tooltips.
- Summary body cards: first piece icon + S/B/H + `+N`; compatibility via `ApparelUtility.CanWearTogether`; preview-tab highlight moved to the tab top.
- Footprints use interfering body part groups; summary adds a Features section (charges/ammo/special) from `SpecialDisplayStats`.
- Footprints now keep direct coverage for placement and blocked cells for the preview; Features is compact per reloadable comp.
- Shared effective plan; persistent cell colors (green direct, blue alternative, yellow interference, neutral hole) and feature tooltips.
- Hover previews hide the persistent colors; right-click a cell clears the piece from all its cells with confirmation.
- Compact equipment grid; Features covers integrated verbs/tools (range) and DLC charged packs.
- Effective plan falls back through alternatives; group move keeps a piece's cells together.
- Fixed summary crash on non-damaging verb projectiles; plan uses the catalog body; WorkType execution order preserved.
- Features is one compact card per item; blocked alternatives keep their red cells under the fallback.
- Cell alternatives count shows from 2 onward, bottom-left; execution order `#N` stays top-left.
- Single planner: `EquipmentResolver` honors `ExecutionOrder`, `ApparelUtility.CanWearTogether` and per-cell alternative fallback, and exposes `CellStates` (direct/interference/conflict + blocker). The editor effective plan is now an adapter over that resolver, so summary, colors and real equip share one source.
- Cell semantics: green primary, blue valid alternative/fallback, yellow reservation, gray free or hole. There is no red. Selection is an outline and never hides the plan fill. The main cell/Global icon stays on the local first (primary); blue cells show the substitute in the corner and yellow cells show the reserver.
- Yellow is a hard reservation: selected pieces reserve their interfering cells, several reservations can share a cell, and any other piece that tries to occupy a reserved cell fails while the cell stays yellow. Green/blue are terminal; forced overrides also reserve their yellow cells.
- A rule with no valid alternative is a hole: its cell stays neutral gray and is listed in `Holes: N` with the blocker. Conflict marking is deferred until every alternative fails, so a same-rule fallback (blue) still works.
- Blue fallbacks reserve their yellow cells internally but do not paint them; only green pieces paint yellow.
- Piece states are derived: green primary, blue any valid alternative (fallback/covered/behind priority), gray no footprint. The editor header reports `Set ready` or `Holes: N` with the cell, wanted piece and blocker; this is the authoritative assembly answer.
- The editor effective plan is cached and rebuilt only when the set changes, not during drawing.
- Legacy cleanup: removed the test-only `ApparelSlotCatalog` and `MoveCell`; `EquipmentSet.CurrentSchemaVersion` is 2 (schema 1 still loads and saves as 2); `EquipmentWeaponInfo` was merged into `EquipmentItemDetails`.
- Pawn Equipment tab Detail now defaults to the real pawn plan (`Pawn plan | Set preview`): active roles, overrides, real stock/availability, Summary weight/features and the union of active sets; the real pawn portrait is shown and `Set preview` keeps the selected-set sandbox.
- The pawn portrait is compact and inline with the current-gear header. The pawn inspect-pane `Profile` tab is restored as the direct launcher for the per-pawn details; the Equipment gizmo left-click equips now and right-click opens the pawn Equipment tab.
- Forced/current fixes: catalog includes worn/vanilla-forced apparel outside the policy filter; vanilla forced handler and Ordered Work overrides are unified; removing/dropping queues vanilla jobs; Summary is actual worn gear. Header is compact. Pawn Equipment workspace rework: compact header (weight bar, active WorkType/set, worn/forced/plan counts) plus a three-column workspace. Weapons and Inventory share the row below Cells; Inventory uses editor-style square flow cards, real carried contents and drag order. Forced-cell reads use persisted overrides plus vanilla OutfitForcedHandler; removal offers inventory/ground. Summary uses actual worn apparel. Addable revalidates availability every frame. Cell right-click supports lock/unlock/remove worn with an L marker and legend; primary right-click moves/drops it; inventory right-click equips exactly one weapon, includes carried items, and Summary general rows show the source apparel icon. Left: **Cells** (worn icon + planned color/blocker, editor-grouped layer combo, smaller cells, Shift/Ctrl multi-select) over **Weapons & equipables** (current primary, inventory, all-game material picker). Middle: **Addable** (map apparel and primary weapons; all when nothing is selected; cell/weapon/material filtering; exact-copy `Wear`/`Equip`) over **Summary** stats (no weight row). Right: **Sets** full-height. The separate worn-apparel list and metadata detail panel were removed. Each section has a framed background and content-sized scroll extents, with distinct scroll owners so sibling scrollbars do not capture each other's drag. Set role lists show assigned sets only with a searchable `+` picker, zebra rows, drag reorder, right-click removal and read/handle tooltips; all WorkType-assigned sets are listed with an Active marker for the pawn's current WorkType. `Equip now` uses every assigned role and never cancels a working pawn. Queued exact copies disappear from Addable while pending; caches refresh every 60 ticks. Short card rows now render one readable line instead of clipping a two-line label.
- Fixed the metadata `IndexOutOfRangeException` when leaving Mannequin mode by relaying out the header before indexing the Detail-only buttons.
- Palette chips and drag cards show a clothing icon when the WorkType has an assigned equipment set; the palette tooltip names the set.
- Local multi-select: plain click selects one cell, Shift/Ctrl toggles, grouped Local keeps the selection, rows only update metadata, and alternatives drag per cell.
- The Detail pane has a `Detail | Mannequin` mode: static Human body + selected apparel, visible even when empty; Plan D uses `ApparelGraphicRecordGetter` with a static Apparel (no Pawn), Plan A falls back to the worn texture, then the item icon. Layers are cached per plan; metrics and the Detail/Mannequin/Compare mode enum are in place.
- Available rows now preview the outcome of adding a piece: green = can be primary, blue = fallback/covered, yellow = blocked by an occupied/reserved cell or incompatibility, gray = no footprint. The marker shares the Added strip and is computed from the cached plan; blue rows show the primary icon, yellow rows the blocker icon.
- One order: `ExecutionOrder` is the only selection/dressing order and `#N` source; `set.Cells` is layout only, and alternatives keep their local priority. Grouped Local uses execution-order numbering and supports per-cell drag; `MoveCell` was removed.

## Runtime validation still required

Automated tests cover pure Core rules and profile behavior. They do not execute Harmony, RimWorld jobs or Unity UI.

Pending in-game checks:

- pre-work `StartJob` ordering;
- dress cancellation on forced/optional interruption;
- `TakeInventory` job behavior;
- Equipment gizmo and palette menus;
- Equipment tab Overrides removal/refresh;
- Common Sense coexistence with `Priority.Last`;
- old-save loading after clothing fields were removed (expected data loss);
- save/load with policy schema 4 (`workTypeOrder` rename).

## Deferred features

- Workstation/home anchor for remote fishing, hunting and cleaning.
- Non-urgent doctor allowlist.
- Growing with cooldown.
- Bulk zone and multi-pawn editing.
- Advanced equipment layout and custom reservations.
- Assigned-workbench priority and `Sort by WorkType`.
- Shared Core extraction for a future medicine mod.

## Architecture direction

Current shape is a modular monolith with a pure Core and RimWorld-facing adapters. See [Architecture](docs/reference/architecture.md).

The next architectural step is not more atomicity. It is separating domain, infrastructure and presentation concerns inside Core before considering a shared work/medicine core.

Historical checkpoints: [archive/status-through-alpha338.md](docs/explanation/archive/status-through-alpha338.md).
