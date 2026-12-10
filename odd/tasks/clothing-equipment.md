# Clothing / Equipment — v1 implementation batches

Branch: `feat/equipment-v1` (current)
Source of truth: `docs/explanation/clothing-equipment-design.md`
Test runner: `scripts/verify.ps1` and `Tests/OrderedWork.Tests`
Baseline: build 0/0; 39 tests passing; no code changes yet.

## Specs

- S1: Implementation follows the canonical v1 spec; appendices are reference only.
- S2: Slots are stable `SlotKey` values; UI order never changes identity.
- S3: Catalog and footprints are derived dynamically from apparel defs.
- S4: Alternatives are stored per cell; active coverage is projected by footprint.
- S5: Sets use `Forced > Mandatory > Emergency > WorkType > Principal`; multiple sets are complementary within a category.
- S6: Equipment/Inventory/Carrying use the pawn Equipment tab; no body cells for equipment.
- S7: Overrides are absolute per-pawn values and can be reverted.
- S8: Editor and Equipment tab share the same cells, layers, metadata, and localization keys.
- S9: Reservations use vanilla `ReservationManager`; no custom ledger/TTL.
- S10: No advanced layout editor, material/quality pickers, icon art, comparison cards, or multi-select info in v1.
- S11: Existing `OrderedWork.Clothing.*` keys remain stable; new UI uses `OrderedWork.Equipment.*` where appropriate.
- S12: Every batch ends with tests/build evidence and a work-unit commit on the feature branch.

## Tasks

- T1: Localization guardrails. Done.
  - Fixed XML encoding declarations to UTF-8.
  - Added `scripts/verify-localization.ps1` for missing, duplicate, orphaned, empty, encoding and code-key checks; hardcoded UI strings are warnings.
  - Integrated it into `scripts/verify.ps1`.
  - Kept existing Clothing keys; documented the Equipment namespace.
  - Acceptance verified with a temporary missing-key fixture: exit 1 with `Missing 'Test.Key' in Spanish`.

- T2: Domain models. Done.
  - `ApparelSlotKey`, `ApparelFootprint`, `ApparelSlotCatalog`, `CellRule`, `CellAlternative`, `EquipmentSetRole`, `InventoryTarget`, `EquipmentOverrides`.
  - Pure/core tests for identity, footprint deduplication, catalog mapping, local priorities, set normalization and merging.
  - Result: 5 new core tests; 44 total passing; no UI/RimWorld dependency.

- T3: Resolver. Done.
  - Priority order, complementary sets, coverage, mandatory check, emergency fallback, equipment overflow, inventory union.
  - Forced/locked preservation and mandatory coverage reporting.
  - Pure tests for priority, WorkType replacement, multi-cell claims, inventory union, forced cells and fallback.
  - Coverage repair remains T9 execution work; no loop.

- T4: Persistence without legacy migration. Done.
  - New `EquipmentSetJsonStore` and `EquipmentSetStore`; schema v1.
  - Legacy `ClothingPresets` are intentionally ignored.
  - Round-trip and delete tests.
  - Result: 52 total tests passing; build 0 warnings.

- T5: View layout model. Done.
  - Auto tabs/rows from cells with injected tab/row selectors.
  - Basic rename/reorder only; no advanced layout editor.
  - Slot identity remains `ApparelSlotKey`; placement is view-only.
  - Acceptance: 1 layout test; reorder/rename leaves cell identity stable.

- T6: Editor UI. Done for the neutral editor.
  - Dynamic square cells, grouped tabs, rows, local alternatives, Added/Available columns, search, add/remove.
  - General/Cell behavior: no cell shows all allowed apparel; selected cell filters by exact cell.
  - Hover footprint preview with 50% icon only on empty cells.
  - Save/load panel with New/Delete/Load; Save As and dirty Save/Discard/Cancel guard.
  - Name editing only in New/Save As; header uses Load/Save/Save As.
  - UI gadgets added: `UiCard`, `UiGrid`, `UiSearchField`.
  - `equip` label added to added alternatives.
  - Pawn source badges remain for T8 Equipment tab.
  - Old `Dialog_ClothingEditor` and `Dialog_ThingDefPicker` removed; overview opens the new editor.

- T7: Metadata. Done.
  - 40 body/layer, global insulation, equipment and inventory sections.
  - Source icons with fixed limit and `+N` tooltip.
  - 60 detail with compare mode, Pick, StatsReportUtility and Info card per pane.
  - Editor uses default material/quality; pawn tab uses actual worn material/quality.

- T8a: Equipment assignment/overrides persistence. Done.
  - Added pawn Mandatory/Emergency/Principal set id lists and `PawnEquipmentOverride`.
  - Added `WorkTypeConfig.EquipmentSetId`.
  - Added additive Scribe fields and normalization; pure assignment rules with one test.
  - 54 tests passing; no UI yet.
- T8b: Pawn Equipment tab. Done.
  - Replaced old Clothing tab with Equipment.
  - Current Gear left: apparel with resolver-derived badges F/M/E/W/P/U, primary, inventory, carrying, weight.
  - Sets right: grouped roles, assigned/available labels, select, open editor.
  - Right-click toggles pawn assignment for Mandatory/Emergency/Principal.
  - Drag assigned sets within a role to reorder.
  - Equipment Overrides view: list, right-click remove, clear all.
  - Metadata mounted from selected set and uses actual worn material/quality.
  - Catalog cached per panel; sets reloaded on a 250-tick TTL.
  - Old clothing overview/preview/grid/list removed; localization warnings 0.

- T9: Equip now and execution. In progress — first execution slice.
  - Resolver plan feeds `Equip now`.
  - Queues vanilla `JobDefOf.Wear` per missing apparel and `JobDefOf.Equip` for primary.
  - Uses map availability, reachability, forbid and pawn reservation checks.
  - Skips already worn and unavailable items; no loop.
  - Search area setting: default radius 30, centered on current worktable job or pawn; whole-map when disabled. Requires master equipment toggle.
  - Feature toggle `equipmentEnabled`: hides UI/tab and skips jobs when off; WorkType equipment is inert. Master guards search-area UI.
  - Approved: automatic bounded coverage repair; vanilla fallback when no set; compact gizmo with temporary search widening; authorized interruptions cancel dress; apparel -> primary -> inventory.
  - Inventory execution is last and deferred until apparel/primary settles.
  - Pending: workstation/home anchor model only; coverage repair, fallback, gizmo, interruption and the automatic pre-work hook landed in L32–L36.
  - Common Sense precedent reviewed: narrow `Pawn_JobTracker.StartJob` prefix, enqueue original before dress jobs, return false; no `TryTakeOrderedJob`.
  - No-worktable cases: use home/outfit-stand anchor for fishing/hunting/far cleaning, not pawn.

- T10: WorkType palette integration. Done.
  - Right-click drawn palette chip; Assign/Reassign, Unassign, Create, Open editor.
  - Unassign appears only with an assignment; Open editor is always available.
  - Create makes a WorkType set and opens it.
  - Delete clears matching `WorkTypeConfig.EquipmentSetId` values.
  - Acceptance: no separate panel; global WorkType set cleanly opened.

- T11: Integration and performance. Done.
  - Catalog/footprints cached by body + apparel policy signature; invalidated on game load; max 32 snapshots with FIFO eviction.
  - Equipment sets use a 250-tick cache; gizmo uses the cached list.
  - Bounded plans, `ListerThings`, vanilla reservations and no per-tick re-equip remain.
  - Acceptance: no all-pawn equipment scan on activation; no per-tick re-equip.

- T12: Refactor phase. Done for the equipment slice.
  - Extracted `EquipmentStockService` (RimWorld stock/reservation search) and `EquipmentPlanBuilder` (persisted assignments -> pure plan).
  - `EquipmentExecutionService` now only orchestrates plan/job construction, queueing and logging.
  - No interfaces added; only real seams were extracted.
  - Stale Features/Policy docs corrected for the implemented equipment layer.
  - Acceptance: behavior unchanged; full suite passes.

- T13: Sanitation Fases 1-3 + UI batches. Done.
  - One resolver planner (`ExecutionOrder`, `CanWearTogether`, per-cell alternatives, yellow reservations, holes).
  - One order; legacy cleanup (catalog/MoveCell out, schema 2, `EquipmentItemDetails`).
  - UI: no red; green/blue/yellow/gray; primary/substitute/reserver badges; `Set ready / Holes: N`; Available markers; full-cell deletion; unique New/Save As names.
  - Tests 75; build 0/0; localization 0/0.
  - Still pending outside T13: Fase 4 (pawn tab), Fase 5 residuals, Fase 6 runtime, UI-LocalOrder multi-select.

- T14: Mannequin preview in the Detail pane. Done.
  - Placement: right 70% Detail pane, `Detail | Mannequin`; Summary stays visible; no cell-area noise.
  - Data: `EquipmentEffectivePlan` selected items (perfect case, green/blue), Human body, no stock/policy; preview label; body visible when empty.
  - Plan D primary: `ApparelGraphicRecordGetter` + static Apparel (no Pawn); Plan A fallback via `apparel.wornGraphicPath`; icon fallback.
  - Rendering: non-pack body/head uses only graphic drawSize/DrawOffset; packs use north offsets and the top-level male scale; layers cached per plan, no per-frame classification/Thing creation.
  - `EquipmentMannequinMetrics`/`EquipmentUiMetrics` hold tunables; `EquipmentMetadataMode` keeps Detail/Mannequin/Compare exclusive.
  - Not doing: live Pawn / `PortraitsCache` / `PawnRenderTree`.
  - Acceptance: selected set shown, blue substitutes shown as worn, no live pawn, no per-frame loads, per-item fallback, Detail/Compare unaffected.
  - Future: weapon slot, holes/yellow legend, exact stuff color.

- T15: Pawn equipment Detail uses the real pawn plan. Planned, no code.
  - Current: the pawn Equipment tab exists in `Dialog_WorkControlDetails.Equipment.cs`; its Detail previews the selected set and its summary rebuilds that set, not the pawn plan. The mannequin is neutral Human.
  - Goal: Detail shows what the pawn will actually wear with active roles (Mandatory/Emergency/WorkType/Principal), overrides, real body/policy/stock and the real execution order. The selected set remains a preview.
  - P1: real plan view (`EquipmentEffectivePlan.FromResolvedPlan`), analysis over the union of active sets, Summary weight/features/sources, status holes/stock; default Pawn plan.
  - P2: source toggle Pawn/Selected set; in Pawn plan use the real pawn portrait for the preview (existing pawn, no new Pawn); synthetic mannequin remains for set preview.
  - P3: expected vs worn mismatch, Equip now polish, overrides/stock status, cache invalidation per pawn/orderVersion/tick.
  - Core tests: union active-set analysis, plan view mapping, source/primary/inventory. UI manual: roles, stock, mismatch, portrait, modes.
  - Decisions: exact Thing forced (option A); identical-copy rebind; no silent quality/durability downgrade; no hard UI reservation (the equip job reserves; show reserved/conflict); search text + quality + durability + cell compatibility; group identical copies; map floor/storage only; Quitar/Cancelar unequips or cancels but leaves the lock, Desbloquear releases; missing exact Thing keeps the lock and shows red. The cell module reuses the editor grid as a shared component; no cell-rule editing in the pawn tab.
  - UI contract (user): actual pawn portrait; assigned-only role lists (Emergency/Primary/Mandatory/Job, Job only when an active WorkType set exists); interactions instead of buttons: `+` beside the role header, drag to reorder, left-click select, right-click menu for modify/unassign, one Modificar button, never a literal delete. The cell module reuses the editor grid design and content (onion/layers + rows) so cells relate visually; no separate RPG redesign. Right-click cell: Bloquear/Desbloquear only; Quitar/Cancelar is one contextual action (pending order cancels, otherwise unequips the worn item without destroying). Adding from the map is forced by default and locks the cell; release with Desbloquear. Selecting a cell refreshes a **searchable** add panel with map floor/storage apparel only (no other pawn inventories, no already-worn items), showing quality, durability and stuff. Search must find the exact requested copy, not just one representative: identical copies grouped with count, different quality/durability/stuff separate. Adding sends the pawn to wear the selected **exact Thing** like a manual order; icon semi-transparent until worn, cancelable. No open-set action here and no overrides view; the editor owns set editing. Current-benefits summary for what is equipped right now.

## Deferred

- Advanced layout presets/editor.
- Material/quality pickers and comparison cards.
- Custom badge icon art.
- Multi-select info comparison.
- Per-entry inventory quality/material.
- Custom reservation ledger/TTL.
- Custom quality-first optimizer.
- NP-hard solver/backtracking.

## Log

- L1: User asked to organize the implementation plan into batches after the design freeze.
- L2: Canonical v1 created; appendices marked; overengineering cuts recorded.
- L3: First batch will be localization guardrails, then domain models and resolver before UI.

- L4: T1 complete: build 0/0, 39 tests pass; localization guardrail 0 errors / 68 hardcoded-UI warnings; missing-key fixture correctly fails.

- L5: T2 complete: pure equipment domain models added with 5 tests; 44 total passing; duplicate cell rules merge alternatives by local priority.

- L6: T3 complete: pure equipment resolver added; 7 resolver tests; 51 total passing; build 0 warnings.

- L7: T4 complete: new EquipmentSets JSON store; legacy ClothingPresets intentionally ignored; alpha data-loss accepted; 52 tests; build 0 warnings.

- L8: T5 complete: pure view layout with tabs/rows, rename/reorder; 53 tests; build 0 warnings.

- L9: T6 first visual slice: new Dialog_EquipmentEditor with dynamic cells/tabs/rows, alternatives, search, save; old clothing editor/picker removed; localization warnings reduced 24→13; visual test pending.

- L10: T6 second slice: square cells, grouped tabs, save/load manager, Save As, dirty guard, UI gadgets (`UiCard`, `UiGrid`, `UiSearchField`); Diátaxis docs added.

- L11: T6 neutral editor complete: General/Cell behavior, hover footprint and 50% empty preview, equip label, save/load contract, UI gadgets. Pawn source badges deferred to T8.

- L12: T7 first slice: reusable EquipmentMetadataPanel mounted below candidates; 40 body/layer summary, 60 detail, default material/quality, StatsReportUtility, Info card; comparison/global sections pending.

- L13: T7 second slice: global insulation rows, 30/30 compare mode with Pick and per-pane Info card; 53 tests; build 0 warnings.

- L14: Priority correction: assignment/overrides persistence must precede Equipment-tab UI; removed static metadata Thing cache; metadata panel guarded with Log.ErrorOnce fallback; nullable suppressions removed from new UI.

- L15: T8a complete: pawn equipment set ids, WorkType EquipmentSetId, PawnEquipmentOverride, additive Scribe/normalization, pure rules test; 54 tests.

- L16: T8b first slice: Equipment tab replaces Clothing; current gear, grouped sets, open editor, metadata; old clothing overview/preview removed; warnings 13→5; assignment interactions and overrides pending.

- L17: T8b second slice: pawn assignment toggle on set right-click, Equipment Overrides view with remove/clear all; warnings now 0.

- L18: T8b functional slice complete: set assignment toggle, drag reorder within role, overrides view, source badges; localization warnings 0.

- L19: T8b done: resolver-derived badges, actual worn material/quality, catalog cache, set TTL; Equipment debug category; 54 tests, 0 warnings.

- L20: T7 complete: equipment/inventory summary, source icon overflow, actual pawn material/quality; 54 tests, 0 warnings.

- L21: T9 first slice: Equip now plan, Wear/Equip job queue, availability/reservation checks, debug logs; coverage repair/fallback/gizmo pending.

- L22: Integrated equipment enable/disable toggle and workbench search area/radius settings; execution filters by current worktable/job or pawn, whole map when disabled.

- L23: Gated search-area settings behind equipment master toggle; documented whole-map fallback, WorkType inertness, and pre-work workstation-anchor gap.

- L24: Common Sense analyzed; StartJob prefix with original queued first and dress jobs at head is the recommended no-loss delay. No-worktable cases need home/stockpile anchors.

- L25: Anchor evaluation: prefer target workbench/bed, then outfit stand, then storage/home, then pawn; reject keyword matching and per-storage gizmos; optional dedicated beacon remains future.

- L26: Short-job and StartJob contention analysis documented: no vanilla duration; use allowlist then EWMA; queue guard bounds accumulation; forced jobs skip; Harmony First/Last tradeoff needs product decision.

- L27: Pre-work queue design refined: Common Sense cleaning is optional; dress jobs prepend to existing queue so dress -> other pre-work -> original; non-work/eating/forced jobs skipped; future provider registry sketched.

- L28: Approved pre-work v1: Priority.Last + prepend, ingest/needs excluded, urgent/medical tending excluded; doctor uses manual Equip now until non-urgent Doctor allowlist exists.

- L29: V1 allowlist, doctor safety threshold proposal, confirmed anchor order, direct-to-item Wear, and pre-work debug fields documented.

- L30: Medical urgency will use vanilla HealthAIUtility/Alert_NeedDoctor only; no custom bleeding formula. Pre-work hook is deferred while T9/T10 continue.

- L31: Approved T9 execution details: auto bounded repair, vanilla fallback, compact search-widening gizmo, authorized cancellation, apparel->primary->inventory order.

- L32: Added compact Equipment gizmo with current/100/200/whole-map quick search and multi-selected colonist execution; setting slider now 25..200.

- L33: Added bounded coverage repair through execution availability: unavailable alternatives fall through to the next local candidate; forced cells and policy remain authoritative; uncovered mandatory cells are logged. No active set keeps vanilla behavior.

- L34: Inventory execution queued after apparel/primary using vanilla `TakeInventory`; counts existing carried items, respects reachability/reservation/search area, and skips missing items without blocking earlier jobs.

- L35: Implemented pre-work `StartJob` hook with Last priority and pure allowlist; queue order is dress, existing pre-work, original work. No tick scan.
- L36: Implemented dress cancellation on forced/optional interruption using a weak pawn/job tracker; queued dress jobs are removed and original work is preserved.

- L37: T10 complete: palette right-click Assign/Create/Open editor; Assign includes Unassign; WorkType set creation; EquipmentSetId cleanup on delete. Read-only View and its editor flag were removed after review.

- L38: T11 performance slice: catalog/footprints cached by body + apparel policy signature and invalidated on game load; equipment gizmo uses cached sets; verified no all-pawn equipment scan and no per-tick re-equip.
- L39: T12 refactor slice: extracted EquipmentStockService and EquipmentPlanBuilder; no behavior changes; 55 tests, 0 warnings. Runtime in-game validation for Harmony hooks still pending.
- L40: Lot 1 cleanup: removed legacy clothing code/models/store/fields/tests/keys; renamed ClothingIconResolver to ApparelIconResolver; 47 tests pass. Overview tab removal is lot 2.
- L41: Lot 2 cleanup: removed DetailTab.Overview, its file, scroll state and localization keys; detail tabs are now Work, Schedule, Zone, Overrides, Equipment; 47 tests pass.
- L42: Lot 3 cleanup: added single EquipmentOverridesMapper, badge plan now uses EquipmentPlanBuilder, equipment overrides appear in Overrides tab, pawn switch resets Equipment tab state, and override removal/clear invalidates the badge plan. 47 tests pass.

- L43: Contract/cache cleanup: `GetEntry` and `GetOrCreateEntry` are nullable, `GetEntry` no longer normalizes on read, dead component `GetOrder` removed, and Work Control lane cache uses `ConditionalWeakTable`. `manualMaxCache` remains tick-scoped by design. 47 tests pass.
- L44: UI feedback/editor pass: palette right-click clears active tooltips and delays them; Equipment editor initial size is screen-aware and sections are proportional; Equip now, gizmo and WorkType assign/unassign report basic results. Build 0 warnings, 47 tests.

- L45: UI review fixes: palette right-click now suppresses active tooltips while a FloatMenu is open; equipment editor uses raw vanilla apparel layers as tabs and body-part groups as rows; gizmo reports only failures; assign/unassign report results; editor sizing is responsive.
- L46: Palette assignment now lists all saved sets; WorkType assignment applies any set as WorkType context. Editor tabs are six vanilla layers plus Other; rows remain body-part groups. Gizmo left-click uses normal radius, right-click opens menu, and unassigned pawns fall back to vanilla. Added duplicate-across-sets resolver test.
- L47: Gizmo now alerts on assigned-pawn no-op as well as no plan, so unreachable/missing stock is visible; unassigned pawns stay silent and vanilla.
- L48: Editor header now separates Load (name button) from New set (empty set creation). Upper editor body is three columns: cells / Added / Available; metadata below. Tabs remain six vanilla layers + Other; tab strip moved below header.
- L49: Editor visual pass: New set button, 4:3:3 Cells/Added/Available modules with established backgrounds and 6px padding, metadata below, 8px gaps, 5% shorter max height, dynamic cell size, and horizontal scroll on the three upper modules.
- L50: Editor body-level vertical scroll is enabled only when squeezed; module backgrounds now use UiPanel with 6px padding, 8px gaps and 4:3:3 weights; horizontal scroll was added to the three upper modules.
- L51: Scroll/visual fix: module backgrounds use EmptyColumn/Card; body-level wheel requires Ctrl so local wheels keep working; global body scroll only appears when squeezed; tab strip is capped at six vanilla layers + Other.
- L52: Editor tabs now support a tooltip on every visible tab and a previous/next carousel when more than seven tabs exist; the strip no longer squeezes arbitrary tab counts.
- L53: Visual/scroll polish: all editor modules use EmptyColumn; tab strip base moved below the header; dirty prompt is a centered styled card; Shift-wheel horizontal reverse fixed; carousel arrow changes log under Equipment.
- L54: Dirty prompt now draws after the editor modules, so the panels stay visible behind the modal card instead of disappearing.
- L55: Content foundation: adding/removing apparel now uses its footprint across every local cell list; no-cell adding is allowed; hover preview order fixed; Added rows show apparel icons; 50 tests.
- L56: Interaction pass: right-click adds/removes, left-click selects and drag-reorders, shift-click toggles cells with OR filtering, hover outlines green/yellow, cell first-item icon persists, and metadata follows hover/selection. 50 tests.
- L57: Interaction correction: per-pane scroll owners prevent mouse capture between module scrollbars; right-click/double-click add-remove; left-click selects metadata; no drag; green/yellow cell outlines and green/blue selection outlines.

- L58: Pinned item interaction: left-click persists selection with a green fill, hover uses green outline, metadata has Unpin, scroll panes use distinct owners, double-click add/remove, drag removed, metadata summary cached for 15 ticks.
- L59: Added list drag restored with a visible `≡` grip and target-row outline; local priority moves are persisted through `EquipmentSetEditing.MoveAlternative` and tested. 51 tests.
- L60: Cleanup pass: removed unused tab/localization keys, removed temporary scroll diagnostics, removed unused CardMuted color, and synced current interaction wording in Work Control and equipment design docs.
- L61: Paso C: configured cells show order `#N · count`, cell rows use zebra, tooltip includes order, and cross-tab hover highlights affected tabs through previous-frame preview.
### Layer/row editor feasibility

- View-only changes (tab labels, tab order, row labels, row order, grouping) can apply hot if persisted separately and the editor rebuilds its `EquipmentViewLayout`.
- Changing the actual `ApparelSlotKey` partition (which body-part/layer cells exist) changes catalog/footprints and needs a restart/rebuild.
- Recommended: make view layout hot; state clearly that identity changes apply after restart.
- L62: Cell content fixed: icon centered, `#N` order badge, local count badge, no text pushed off-card; apparel row tooltips now include description, footprint, armor/insulation, count/order and actions.
- L63: Empty-cell interaction: hover-only dim highlight, selected cell stays green, empty tooltip names body part/layer and actions.
- L64: Empty cells now show body-part + official layer inside the square using tiny ellipsized text; tooltip remains the full explanation.
- L65: Scroll panes now reserve vertical/horizontal tracks only when content overflows, removing the phantom width and anchor shift in short lists.
- L66: Paso D: Added module now has Global/Local scopes, search, global cell rows with primary apparel/#N/count, click-to-cell/tab switch, and global drag reorder through EquipmentSetEditing.MoveCell. 52 tests.
- L67: Added-scope polish: Global single-click selects, double-click enters Local, right-click removes with confirmation; Local rows show only the item name; Summary/Global rows use taller cards.
- L68: Row height now derives from text line height for Summary/Global; fixed missing Local key; Global selection uses green fill only for selected cells; Global single-click selects, double-click enters Local, right-click confirms removal.
- L69: Global right-click now removes the row primary apparel from every cell containing it, matching local footprint removal; confirmation text updated.
- L70: Global semantics corrected: deletion removes the target cell and every cell sharing any of its apparel, leaving unrelated cells in order. Added Group action (stable primary grouping), global hover/shift selection, and grouped read-only Local for multi-cell selection. 54 tests.
- L71: Corrected global deletion: target cell is removed whole; other cells lose only matching defs and become empty if nothing remains. Updated test and confirmation copy.
- L72: Summary content height now counts section headers exactly; rows no longer render under the scrollbar in the resumen module.
- L73: Fixed vertical-scroll overlap in Added/Available by evaluating horizontal overflow against the original outer width, not the width reduced by the vertical track.
- L74: Paso E: Weapon/Tool module below Cells with a large primary-equipment card, Choose/Clear, primary-equipment candidate search, and description tooltip. Removed temporary shift-wheel debug log.
- L75: Weapon card is mouse-driven: left-click opens the primary-equipment filter, right-click clears. Tooltip now reports ranged and melee characteristics.
- L76: E.1 weapon alternatives: PrimaryEquipmentAlternatives list, resolver plan list, execution fallback to first available, local weapon list UI; 55 tests.
- L77: Weapon alternatives now use the local weapon module list; weapon module grew to avoid clipped cards; deleting the active set clears selection and shows empty Load/New state; weapon tooltip labels localized.
- L78: Weapon alternatives moved out of the weapon module into Added Local; card selection keeps Available in weapon mode until toggled or an apparel cell is selected.
- L79: Weapon alternatives now use the shared Added Local list with only names; weapon module has no internal list. Dirty prompt is a modal window that blocks background input while keeping editor panels visible.
- L80: Fixed weapon right-click removal on the actual set list, filtered already-chosen weapons from Available, added hover/pin outlines to weapon candidates, made weapon card selection green, toggle-click deselects clothing cells, and stopped metadata from instantiating UniqueWeapon comps for weapons.
- L81: Weapon candidates now use left-click select and double/right-click add; local weapon removal uses the saved list; deleting the active set creates an unsaved empty draft; weapon metadata no longer spawns UniqueWeapon Things and shows combat stats.
- L82: Structural refactor: split Dialog_EquipmentEditor into Cells, Added, Available and Weapon partials. Main file reduced from 1335 to 457 lines; behavior unchanged, 55 tests.
- L83: Extracted EquipmentWeaponInfo as the single weapon stat/tooltip source; editor and metadata now share it. No ThingMaker path. Dialog_EquipmentEditor split remains behavior-preserving; 55 tests.
- L84: Cleanup: removed diagnostic [Resize]/[Tabs] logs and synchronized current documentation to 55 tests and removed stale temporary-scroll wording.
- L85: Removed the legacy pawn Profile inspect tab, its summary panel, Harmony injector and OrderedWork.Profile localization keys. 55 tests.
- L86: Added EquipmentEntry/ExecutionOrder as the single ordered entry model for cells, weapon and inventory; plan carries the order and execution jobs follow it. 57 tests.
- L87: Updated current pending lists in STATUS/CHECKLIST and current reference docs; removed stale fixed-order wording; documented ExecutionOrder and remaining inventory/weight/layout work.
- L88: Inventory module: responsive square-card flow, add card, quantity controls, inventory candidate search, reserve weapons, ExecutionOrder integration. Weapon/inventory global right-click removes entries with confirmation.
- L89: Global selection fixed: weapon/inventory entries stay in Global on single click, selected entries are green, Available follows the selected context, and double-click scope switching was removed.
- L90: Inventory UX refinement: quantity badge top-right, functional +/- buttons, local inventory list with drag, context switches when selecting a different cell, selected inventory/weapon rows stay green in Global.
- L91: Inventory polish: icon/count/buttons only in cards, top-right count, functional quantity buttons with Ctrl/Shift steps, local inventory list, green module frame, weapon metadata InfoCard without ThingMaker, and cell/context resets for Available.
- L92: Inventory/local polish: item cards hide names but local rows keep them, quantity buttons and Ctrl/Shift steps work, inventory column layout reserves vertical gutter, weapon module width reduced, and click context is centralized for global entries.
- L93: Added docs/how-to/change-safety.md as the mandatory before/after module checklist and linked it from the documentation map and README.
- L94: Context and metadata polish: exclusive selection contexts, single-click Local for all global entries, local inventory names restored, quantity modifiers, inventory gutter-aware layout, vanilla InfoCard for weapons, and project AGENTS.md entrypoint.
- L95: Exclusive editor context extracted to `EquipmentEditorContext` (Core) with 4 tests; `Dialog_EquipmentEditor.Context.cs` centralizes transitions and fixes `DrawCell` not clearing the stale inventory/global entry; 61 tests, build 0/0, localization 0/0.
- L96: Visual consistency batch: hover on weapon card, cells and weapon-local rows; selected outline in grouped and inventory-local lists; inventory module deselects from any inventory card; weapon alternatives drag-reorder via `MovePrimaryAlternative`; Group button disabled when `IsGroupedByPrimary`. Suite now 62 tests (docs corrected from the stale 57/61 count), build 0/0, localization 0/0.
- L97: Removed `EquipmentSet.PrimaryEquipmentDefName`; `PrimaryEquipmentAlternatives[0]` is the single source in UI, resolver and plan builder. Legacy set JSON storing only the scalar loses the primary (accepted); 62 tests, build 0/0, localization 0/0.
- L98: Expected weight in the metadata summary: pure `EquipmentWeightCalculator` (first alternative per cell, first weapon, inventory counts) with two tests; yellow over carrying capacity and an explanatory tooltip. Suite 64 tests, build 0/0, localization 0/0.
- L99: Neutral editor weight comparison uses the baseline human carrying capacity (`ThingDefOf.Human` abstract stat) instead of skipping the check; the pawn tab keeps using the real pawn. Suite 64 tests.
- L100: Metadata M1: summary and detail render as two separate framed panels (40/60) with the shared `UiPanel` chrome; the summary uses per-row heights and the expected-weight row is single-line. Detail content, compare behavior and the info card stay for M2.
- L101: Metadata M2a/M2b: detail now builds filtered stat sections per item type (weapon/melee/ranged, apparel, basics, drug/addiction) with no description, more spacing and horizontal scroll; quality and material preview selectors use `StatRequest` (no weapon Thing) with a quality float menu and a searchable material dialog. Layout is 30/70, compare panes 35/35.
- L102: Metadata coherence: Compare is disabled without a pin, re-anchors to the current pin and turns off on unpin; detail and material rows use zebra; the material picker is an interactive text list; the info card inherits the preview material (quality for non-weapons).
- L103: Compare marks the previous pin as the fixed blue target and returns the selection to the current pin when off; the pin button stays visible but disabled without a pin; the info card button is shorter.
- L104: Removed the legacy `scheduleWorkOverrides` field, scribe, migration, model and normalizer. `PawnWorkOrder.order` stays because `SetOrder` writes it and `GetOrder` reads it; `workPresetId` is never resolved, so removing `order` would break per-pawn orders.
- L105: Renamed `PawnWorkOrder.order` to `workTypeOrder` with Scribe key `workTypeOrder` and policy schema 4; call sites and docs updated. Old saves lose their per-pawn order (accepted).
- L106: 1B shared renderer: `Dialog_EquipmentEditor.Rows.cs` exposes `DrawCandidateCard` and `DrawLocalRow`; candidate lists and local added lists share the chrome while keeping names, order, drag handles, quantity buttons and match markers.
- L107: Detail now includes `StatCategoryDefOf.EquippedStatOffsets` (equipped modifiers). Adding apparel with no selected cell selects the first footprint cell in layout order, switches to its tab and previews the footprint. Removed the unused `workPresetId` placeholder.
- L108: Compare panes inverted (blue target left, current green selection right) with value colors: yellow equal, green different, red only one side. Fixed the hover-preview green border artifact by resetting `GUI.color` in `UiPanel`, using fill-only selection in local rows and insetting the cell preview outline.
- L109: Equipment summary rebuilt: effective plan from execution order (first alternative, first-wins), total weight + general stat offsets first, body-part groups with first-piece S/B/H, per-piece tooltips and source icons; no weapon/inventory rows. Weight calculator now takes effective apparel defs; preview cells use a tinted fill. Conflict-red cells and moving a principal object across all its cells remain for the next batch.
- L110: Summary body cards now show the first piece icon + S/B/H and `+N`; tooltip lists each piece (no temperature); armor percent-formatted. Effective plan uses `ApparelUtility.CanWearTogether` (full/upper helmet, teeth/mouth, moddable cases). Preview-tab highlight moved to the tab top, removing the floating green line.
- L111: Footprints now use `GetInterferingBodyPartGroups` (the same interference as `CanWearTogether`), so invasive pieces show every blocked cell and preview tab. Summary adds a Features section from `SpecialDisplayStats` (max charges, reload cost, destroy on empty) for charged belts without hardcoding a comp. Conflict-red cells and the execution group move remain for the next batch.
- L112: Separated direct coverage (placement/summary) from interfering blocked cells (preview warning/tabs), fixing the scarf/cap false conflict. Features is now one compact row per `CompProperties_ApparelReloadable`/`CompProperties_EquippableAbilityReloadable` (max charges, ammo/refill, destroy on empty) with no generic noise.
- L113: Shared `EquipmentEffectivePlan` now drives the summary and the persistent cell colors: green direct, yellow interference, red conflict with a blocker tooltip. Features shows comp `SpecialDisplayStats` entries in the tooltip (charges/reload/range). Group move and automatic alternative fallback remain.
- L114: Hovering Local, Global or Available hides the persistent plan colors and previews only the hovered piece (Global/grouped hover now sets the preview). Right-clicking a cell asks for confirmation before removing the piece from every cell it occupies.
- L115: Reduced the grid cell size/row gap for a compact layout. Features now includes `EquipmentWeaponInfo` verb/tool rows (range) and `CompProperties_ApparelVerbOwnerCharged` charges, covering the Anomaly turret pack, Odyssey hunter pack and Medieval Overhaul tool shields.
- L116: Effective plan falls back through a cell's alternatives and marks a cell red only when none can be placed. `MoveExecutionGroup` moves every cell of a dragged piece together (internal cell reorder preserved), with a Core test; suite 65 tests.
- L117: Fixed a metadata summary NullReferenceException when a verb projectile spawns a thing instead of dealing damage (Anomaly turret pack / Odyssey hunter pack). The effective plan now uses the catalog body instead of hardcoded Human, and `AsWorkTypeSet` preserves the WorkType set execution order.
- L118: Features is one compact card per item with all its features in the tooltip; blocked alternatives keep their red cells while the fallback selects another alternative (the previous red was lost when the fallback hid the block).
- L119: UI-0: cell alternatives count now appears only from 2 onward and sits bottom-left; the execution-order `#N` stays top-left. Sanitation plan saved in Engram `orderedwork/equipment-sanitation-plan`; next is Fase 1 (single planner).
- L120: Sanitation Fase 1: EquipmentResolver now walks cells in ExecutionOrder (layout fallback), enforces ApparelUtility.CanWearTogether, tries alternatives in priority order and fills EquipmentPlan.CellStates (direct/interference/conflict + blocker). EquipmentEffectivePlan is now a Principal-preview adapter over that resolver, so summary, persistent colors and real equip share one planner. Added two Core resolver tests; suite 67/67; build and localization clean.
- L121: UI-Red colors: selection is now an outline and no longer paints a blocked cell green. Green = primary, blue = fallback alternative, yellow = interference, red = empty-but-blocked. Alternatives count badge is blue; selecting a conflict cell draws the blocker icon persistently. Resolver skips self-compatibility and records the selected alternative priority.
- L122: Fase 2 (one order): ExecutionOrder is the only selection/dressing order and #N source; set.Cells is layout only; alternatives keep local priority. Grouped Local is ordered by execution order, uses the same #N, and supports per-cell drag on the block header. Removed test-only MoveCell; its test now covers moving a cell execution entry.
- L123: Yellow is a hard reservation. Selected pieces and forced overrides reserve their BlockedCells; several reservations may share a cell, but a candidate whose direct cell is reserved by another piece is rejected and red. A candidate whose own blocked cell is occupied is rejected (its yellow was taken). Precedence green/blue > red > yellow. MarkCellConflict now protects blue as well as green. Two new resolver tests; suite 69.
- L124: Red is a hard block for later placement. Conflict marking is deferred until all alternatives in a rule fail (so a same-rule fallback still works), and impossible cells reject later pieces. Evaluation reads direct cells as red > yellow > green/blue > gray. Added a resolver test; suite 70.
- L125: Corrected red semantics: red is a failure marker, not a hard block. A later piece may occupy a red cell (green/blue) or reserve it (yellow). Green/blue remain terminal; yellow remains a hard reservation. Conflict marking stays deferred until all alternatives fail so same-rule fallbacks work. Replaced the red-not-reused test with two tests (red becomes green, red becomes yellow); suite 71.
- L126: A failed invasion of a yellow cell no longer turns it red. MarkCellConflict protects Interference as well as Direct/Alternative, so the reservation stays yellow for the next piece; only the invader's other cells turn red and name the reserver. Test extended with a multi-cell invader; suite 71.
- L127: Simplified the editor model. The plan analysis now reports holes (rules not Direct/Alternative) and derived piece states (green primary, blue fallback/fully covered, red with a hole). Red is written only on the failed rule cell; blue fallbacks reserve yellow internally without painting it. The editor header shows Set ready / Holes: N with blockers, lists show piece-state strips, and the effective plan is cached by change. Added two tests; suite 73.
- L128: Fase 3 legacy cleanup. Removed the test-only ApparelSlotCatalog and its test (72 tests). EquipmentSet.CurrentSchemaVersion is 2; schema 1 is still accepted (store minimum stays 1) and is rewritten as 2 on save. Merged EquipmentWeaponInfo into EquipmentItemDetails (WeaponLines/WeaponTooltip), updating the summary and weapon tooltip callers; deleted the old file.
- L129: Added a schema-1 upgrade test for equipment sets; suite 73.
- L130: Available rows now preview adding a piece with the same left state strip as Added: green can be primary, blue would be a fallback or is fully covered, red conflicts (including hidden blue reservations). EquipmentPlanAnalysis.EvaluateCandidate is pure Core and cached per plan; added a test; suite 74.
- L131: Removed red from the equipment editor. The palette is green (primary), blue (valid alternative/fallback), yellow (reservation) and gray (free/hole). Failed rules are neutral holes listed in Holes: N, not red cells. Blue cells and rows draw a tiny primary/winner icon. Available markers are green/blue/gray with the blocker icon and tooltip. Blue fallbacks still reserve yellow internally without painting it. Suite 74.
- L132: Fixed cell right-click removal: both the cell and Global paths now call ConfirmRemoveCell/RemoveTargetAndSharedItems, clearing the target cell's full alternative list and removing those defs from other cells. Reversed the visual: the main cell/Global icon is the local first (primary); blue cells/rows show the substitute in a 14px corner badge and yellow cells show the reserver. Local row badges are 14px. Added Substitute/ReservedBy, removed the old clear-cell keys. Suite 74.
- L133: Fixed the New/Save As name dialog: EquipmentSetNaming.UniqueName pre-fills a unique default (New equipment 2, 3...), case-insensitive; the load dialog uses the localized default; the dialog height is 180 so the error row no longer clips the buttons; editing the name clears the error. Added a Core test; suite 75.
- L134: Mannequin decision recorded as T14. Detail pane (70%) will host a `Detail | Mannequin` mode. Plan A: static paper doll with worn apparel textures (`apparel.wornGraphicPath` via `GraphicDatabase`, Single/Multi south), layer order, per-item fallback to `uiIcon`, no Pawn/Thing, cache by set change. Plan D fallback: `ApparelGraphicRecordGetter` with a static Apparel Thing (no Pawn); more accurate in material/color, cost is a few Apparel Things per change. Prototype/measure; promote D only if negligible. Live Pawn/PortraitsCache rejected. No code yet.
- L135: Implemented the mannequin prototype in the Detail pane. `EquipmentMetadataState.Mannequin` + header toggle; `EquipmentMannequinPreview` draws a static Human body with `EquipmentEffectivePlan.GetMannequinPiece` (Plan D `ApparelGraphicRecordGetter` + static Apparel, Plan A `apparel.wornGraphicPath` via `GraphicDatabase`, icon fallback), layer-sorted, cached per plan/change, no live Pawn. Draws body via `Graphics.DrawTexture` with the material; body graphic `Naked_Male` + neutral head oval. Tests 75; build 0/0; localization 0/0. Pending visual check.
- L136: Mannequin visual pass 2. Body rect follows the body texture aspect; head uses a neutral HeadTypeDef graphic at the same body rect (removed the floating oval); apparel draws at the body rect instead of scaling by drawSize; Mannequin header hides Compare/Unpin/Pick; list rows are 36 px with name/layer separated. Build 0/0; tests 75; localization 0/0.
- L137: Mannequin pass 3. Each graphic draws at its own drawSize/DrawOffset around the pawn center; head at BodyTypeDef.headOffset; only Head/Neck/Torso/Shoulders/Arms/Legs groups are drawn; gloves/boots/rings/shields are list-only with "icon only". Fixes the shared-height overlap and the fake limbs. Build 0/0; tests 75; localization 0/0.
- L138: Mannequin pass 4 after inspecting vanilla PawnRenderTree: Humanlike has Body + ApparelBody (layer 20) and Head + ApparelHead (layer 70). Headgear (Head/FullHead/UpperHead) now draws at the head anchor; body apparel at body center; order body → body apparel → head → head apparel. Fixes the helmet/mask appearing in the torso and the detached head layers. Build 0/0; tests 75; localization 0/0.
- L139: Mannequin pass 5. Applied wornGraphicData.south offset/scale + Male body-type data; skipped Belt utilities (quiver/turret pack/shield belt) from the body; scaled to 82%; head down 3% body. Build 0/0; tests 75; localization 0/0.
- L140: Mannequin pass 6. Back utilities (Belt/renderUtilityAsPack: quiver, turret pack) draw behind the body; shields stay list-only. LayerOrder now uses DrawData.LayerForRot(South) so the pelt/cloak (40) covers the shirt (0) and sits under the apron (100). Head down 6% body; size 82%. Build 0/0; tests 75; localization 0/0.
- L141: Mannequin pass 7. The body always renders (empty set included); the list shows the empty hint and updates by change. Head nudge: +2.5% body width right, 6% body height down, on top of BodyTypeDef.headOffset. Build 0/0; tests 75; localization 0/0.
- L142: Mannequin pass 8. Back utilities lowered 10% body; body center includes body DrawOffset; head +4% right and 4.5% down; body visible when empty. Build 0/0; tests 75; localization 0/0.
- L143: Mannequin pass 9 after decompiled vanilla API review. BaseHeadOffsetAt South = (0,0,headOffset.y); removed artificial head x/y nudges; use Male_AverageNormal; body center includes DrawOffset; BeltScaleAt = south.Scale * male.Scale (fixed multiply). Back utilities keep the 10% down visual bias. Build 0/0; tests 75; localization 0/0.
- L144: Adopted the two-strike rule (documented in docs/how-to/change-safety.md). If the same symptom survives two tested code changes, stop: prove the build is loaded (hash/timestamp/build marker + full game restart), reproduce with evidence, inspect the RimWorld assemblies/decompiled APIs and primary sources, then make one targeted third change and record the root cause and verification.
- L145: Mannequin pass 10. Head +2.5% body down (`HeadDown`); back utilities +12.5% more down, 22.5% total (`BackUtilityDown`). Build 0/0; tests 75; localization 0/0.
- L146: Mannequin pass 11 + constants. `EquipmentMannequinMetrics`/`EquipmentUiMetrics`; BackUtilityDown=0 (trust vanilla BeltOffsetAt; fixes packs at feet); `EquipmentMetadataMode` enum (Detail/Mannequin/Compare) with computed bools; documented the metrics guideline. Build 0/0; tests 75; localization 0/0.
- L147: Mannequin pass 12 after API verification. `HeadTypeDef.GetGraphic` uses Vector2.one; the head was loaded with bodyGraphicScale (1.5) -> 50% inflated. Fixed to Vector2.one; body scale 0.75; IsBackUtility only renderUtilityAsPack; 12% pack down. Build 0/0; tests 75; localization 0/0.
- L148: Mannequin pass 13 after full API inspection. Non-pack body/head apparel uses graphic drawSize/DrawOffset only (wornGraphicData is pack-only per PawnRenderNodeWorker_Apparel_Body); packs use BeltScaleAt = direction.Scale * top-level male.Scale (0.6) and north offsets. This fixes inflated packs and the high backpack. Build 0/0; tests 75; localization 0/0.
- L149: Mannequin achieved and cleanup. `EquipmentEffectivePlan` now builds a cached `MannequinLayer` plan lazily; the renderer only draws those layers (no per-frame classification/OrderBy/GetMannequinPiece). Classification/order helpers moved to the plan; removed unused `MannequinPiece.Icon`, `MannequinLayer.Icon`, `CornerBadgePadding` and the obsolete mannequin deferred section. Consolidated the mannequin changelog into one bullet; T14 marked done. Build 0/0; tests 75; localization 0/0.
- L150: UI-LocalOrder multi-select. Plain cell click selects one; Shift/Ctrl toggles; clicking the only selected cell keeps it. Grouped Local keeps the selection when clicking a header/row (metadata only), supports per-cell alternative drag inside a block, and header drag moves that cell. Build 0/0; tests 75; localization 0/0.
- L151: Available preview yellow/gray polish. Candidate evaluation now returns Green/Blue/Yellow/Gray; Yellow = incompatible, occupied/reserved direct cell, occupied blocked cell, hidden reservation or mixed covered/free; Blue = fallback or fully covered; Gray = no footprint. UI strip/badge/tooltip updated; tests updated with a reserved-cell case. Build 0/0; tests 75; localization 0/0.
- L152: WorkType palette equipment indicator. Chips and drag card show a clothing icon (`Apparel_Duster`, fallback Tribal/Pants) when `GetWorkTypeSet` returns a set; palette tooltip adds `Equipment: <set name>`. Build 0/0; tests 75; localization 0/0.
- L153: Planned T15 pawn equipment Detail. The existing pawn Equipment tab previews the selected set; T15 makes its Detail use the real pawn plan (active roles/overrides/body/stock/order) with a Pawn/Set source toggle, real-portrait Mannequin in Pawn mode, status/mismatch polish and Core tests. No code yet.
- L154: Pawn Detail UI contract clarified. Actual pawn portrait; assigned-only Role lists with add/reorder/unassign/modify (no literal delete); Job only when active; integrated compact cell panel without search; right-click remove/force/equip; compact map-available picker that replaces (not groups) with wearability validation; forcing replaces the separate overrides view. Planned only.
- L155: Pawn Detail interactions simplified. Sets: + add, drag reorder, left select, right-click modify/unassign, one Modificar button, no delete. Cells: left select, right-click Bloquear/Desbloquear, Quitar (only if worn), Cancelar pending; map add replaces the cell, locks it and queues a manual-like wear order (semi-transparent until worn). No overrides view; current-benefits summary. Planned only.
- L156: Pawn Detail interaction model adjusted. Removed Abrir set from the pawn tab; only individual assignment + lock/release. Quitar/Cancelar merged contextually. Add panel refreshes per selected cell with map floor/storage apparel only, showing quality/durability/stuff and grouping identical copies; adding forces/locks by default and queues a manual-like wear order (semi-transparent until worn, cancelable). Open: whether the exact Thing or only the def is forced. Planned only.
- L157: Pawn Detail adjusted again. Cell module reuses the editor grid/rows (onion) with the same content; add panel has a search and shows exact map copies with quality/durability/stuff, grouping identical copies. Selecting forces the exact Thing (option A) with identity fallback, because filtering quality/durability without forcing the copy is meaningless. Still planned; remaining questions are search/filter fields and exact-Thing fallback/reservation semantics.
- L158: Final T15 decisions. Force exact Thing; auto-rebind only to an identical copy, otherwise red/missing with lock retained (no quality/durability downgrade). No hard UI reservation; the equip job reserves and the UI shows reserved/conflict. Search by text + quality + durability + cell compatibility; group identical copies; map floor/storage only. Quitar/Cancelar unequips/cancels but keeps the lock; Desbloquear releases. Shared editor grid component. No blocking 2-option decisions left.
- L159: T15 P1. Pawn Equipment tab Detail defaults to the real pawn plan: EquipmentPlanBuilder.Build returns plan + active sets; EquipmentEffectivePlan.FromResolvedPlan maps it; multi-set EquipmentPlanAnalysis; Summary uses plan items/primary/inventory; `Pawn plan | Set preview` toggle; real pawn portrait; cache/invalidation. Added union-analysis test; suite 76.
- L160: Fixed the Detail metadata `IndexOutOfRangeException` when leaving Mannequin mode (header was laid out for two columns before the click). The pawn portrait is compact and inline with the current-gear header. Restored the pawn inspect-pane `Profile` tab (removed in the legacy cleanup) as the direct launcher for the per-pawn details. The Equipment gizmo left-click equips now; right-click keeps the radius/whole-map actions and opens the pawn Equipment tab. Removed the temporary `Pawn gear` top-bar button; only the clothing editor and Details remain. Build 0/0, tests 76, localization 0/0. Runtime visual check pending.
- L161: Pawn Equipment workspace slice. Removed the worn-apparel list and the metadata detail panel from the pawn tab. New layout: compact header (portrait/weight/carrying/primary/inventory), **Cells** (layer tabs, body rows, worn icon + plan color/blocker tooltip) and **Addable** (map-only exact-copy candidates for the selected cell, quality/stuff/durability, click to queue `Wear`). Set roles now list assigned sets only with `+`, drag reorder and right-click removal; `Job` only with an active WorkType set. `UiCard` now collapses short two-line cards to one readable line instead of clipping; row heights are content-sized where subtitles are used. Build 0/0, tests 76, localization 0/0. Next: pending/lock semantics, grouping identical exact copies, reservation/conflict display, `Ahora` benefits and expected-vs-worn mismatch.
- L162: Visual/behavior refinement after first workspace test. Layer selector is now a combo float using the editor's layer groups; cells are 24-34px with click + Shift/Ctrl multi-select. Each section has a `UiPanel` background and content-sized scroll extents; set actions moved to a dedicated row. Addable shows every available copy when no cell is selected and filters to any selected cell; no selection is required. `+` now opens a searchable `Dialog_EquipmentSetPicker`, and assigned set rows process right-click/drag before the card click. `Equip now` was confirmed to use all assigned roles and got a tooltip. `UiCard` row height and text vertical centering fix descender clipping. Build 0/0, tests 76, localization 0/0. Next: lock/force/pending, identical-copy grouping, reservation/conflict, `Ahora` and expected-vs-worn.
- L163: Three-column workspace layout. Header full-width; left column Cells (top) and Weapons & equipables (bottom); middle column Addable (top) and Summary stats (bottom); Sets full-height on the right. Addable now includes map primary weapons as well as apparel; selecting a cell filters apparel, selecting the primary row filters weapons, and the material picker uses every `IsStuff` def in the game. Clicking a candidate queues `Wear` or `Equip` on the exact copy. Summary uses `EquipmentSummaryBuilder` (weight, equipped offsets, features, body groups). Sets gained zebra rows and read/handle tooltips (role order, drag, right-click, Job global hint). Next: lock/force/cancel, identical-copy grouping, reservations, `Ahora`/mismatch.
- L170: Removed weapon material selector; primary/cell right-click now evaluated before card input; lock labels name equipment; lock cancels tracked jobs; tracker uses TryAddOrTransfer once; catalog refreshes every 60 ticks. Build 0/0, tests 76, localization 0/0. Unconfirmed: runtime ghost scarf, actual inventory transfer.\n- L169: Fixed invisible inventory panel (layout split was not applied), cell right-click always lists inventory/ground (disabled when no worn), catalog includes forced items outside policy, removal jobs plus `EquipmentTransferTracker` for inventory completion. Build 0/0, tests 76, localization 0/0. Unconfirmed: runtime inventory transfer, forced item not worn, ghost scarf.\n- L168: Deep forced/summary/removal research: catalog now includes worn/vanilla-forced apparel even when policy excludes, vanilla OutfitForcedHandler unified with Ordered Work overrides, removal/drop queued as vanilla jobs, summary actual worn only. Build 0/0, tests 76, localization 0/0.\n- L167: Linked forced cells with vanilla OutfitForcedHandler for worn apparel; removal split into inventory/ground; Summary now actual worn gear; cell forcing reads persisted overrides and vanilla forced state. Build 0/0, tests 76, localization 0/0.\n- L166: Header compacted to 88px with weight bar and status counts; Weapons/Inventory split under Cells; inventory square cards use real carried contents, drag order and right-click equip; Addable validates availability every frame; forced-cell reads use persisted overrides. Build 0/0, tests 76, localization 0/0.\n- L165: Interactive polish: centralized UiCard hover, cell right-click lock/unlock/remove worn with forced L marker/legend, primary weapon right-click move/drop, inventory right-click equip exactly one weapon plus carried items, Summary source icon. Translation keys added. Build 0/0, tests 76, localization 0/0.\n- L164: Workspace polish. Summary drops the weight row and localizes section labels. Every pawn-tab scroll pane gets its own owner token, fixing mouse-drag capture between Addable/Summary/Cells/Sets/Weapons/Overrides. Pending exact copies are hidden from Addable until a bounded refresh; candidate/plan caches refresh every 60 ticks. WorkType sets are enumerated from every `WorkConfigProfile` entry, with an Active marker for the pawn's current WorkType. `Equip now` queues behind a working pawn instead of cancelling it, keeps vanilla on no plan, and skips worn/primary/inventory-ready items. New strings added in EN/ES/ES-LatAm. Build 0/0, tests 76, localization 0/0. Next: inventory selection/pickup order and draggable editor cells.
- L171: Temperature/resistance/inventory slice. Pawn header now reads StatDefOf.ComfyTemperatureMin/Max (the real pawn comfort range; Insulation_Cold/Heat are apparel stats) and the weight bar is removed. Summary resistance rows choose the strongest piece per body group (sum of S/B/H, then individual stats) and use actual worn Thing stats when available; source icons remain capped at two with +N. Inventory gained an Actual/Required switch: Required lists one card per def with set demand, signed pawn override, target/actual, Dynamic/Fixed mode and +/- controls; + opens a generic searchable def picker. Resolver now exposes InventoryFromSets, InventoryFromOverrides and InventoryModes; kind=inventory is a signed delta; Fixed trims surplus only while undrafted, Dynamic never trims, and inventory jobs/search are skipped while drafted. Stock search prefers quality, then durability, then material value, then distance and can fill from multiple stacks. Added a Core resolver test; suite 77/77, build 0/0, localization 0/0. Runtime visual/log check pending.
- L172: Inventory required-card polish and weight fix. Header weight is now explicit equipment + apparel + inventory + carried mass, with a breakdown tooltip; MassUtility.GearAndInventoryMass omitted the carry tracker. Required cards show only the expected count top-right, with D/F top-left and −/+ anchored to the bottom corners; large counts use a compact 9999+ cap. Runtime visual check pending.
- L173: Capacity and count polish. Header capacity now uses MassUtility.Capacity(pawn) so backpack/accessory Capacity patches (e.g. +50) match the vanilla stats panel; the weight tooltip keeps the equipment/apparel/inventory/carried breakdown. Shared UiQuantityStep gives both the set editor and Required inventory x1/x10/x100/x1000 via Shift/Ctrl; editor counters use the full top row, show their quantity in the tooltip, and the +/- buttons advertise the shortcut. Required inventory reductions keep zero-target cards visible (signed negative delta) so a set-driven item can remain listed while collecting nothing. Runtime check pending.
- L174: Fixed signed inventory deltas. The resolver no longer treats every negative override as forbidden/target-0; 	arget = max(0, sets + delta) and InventoryFromOverrides keeps the actual signed delta. Legacy orbidden moved to ForbiddenInventory. The Required view now keeps set-driven zero targets visible, prunes orphan zero/negative overrides when no set remains, and retains positive custom overrides. Shared UiQuantityStep is used by editor and Required counters. Header capacity uses MassUtility.Capacity; mass sums are allocation-free loops. Core negative-delta assertion added; suite 77/77.
- L175: Created authoritative next-batch plan at odd/tasks/equipment-next-batches.md: B0 inventory plan simplification and B1 behavior-preserving cleanup first, then B2 set groups, B3 gizmo, B4 autonomy. Linked from the docs map and technical-debt order. No feature behavior changed.
- L176: Added B1.5 Required inventory order to the batch plan: one cell per Def, active-set/override counts merged, per-pawn persisted order, new Defs appended, existing positions preserved, drag persisted, execution/search ordered, no-stock continuation. B1.5 runs after B0/B1 and before set groups; no code changed.
- L177: B1 structural cleanup complete. Split Actual inventory into data/action partials and Required mutations/orphan pruning into their own partial; removed the dead session-only Actual drag fields and move helper; shared UiQuantityStep remains. No feature behavior intended; build 0/0, tests 77/77, localization 0/0. B0 and B1.5 remain.
- L178: B1.5 Required inventory order. Added PawnWorkOrder.inventoryOrder (scribed), EquipmentInventoryOrder merge/order helper, plan-builder ordering, persisted drag in Required, and execution over ordered InventoryEntries. Set edits now refresh via EquipmentSetStore.Version; tests 78/78, build 0/0, localization 0/0. Runtime validation pending.
- L179: B1.6 set-editor inventory order parity. Inventory cards render in EquipmentSet.ExecutionOrder; card drag and Added/Local drag both call MoveExecutionEntry, so they stay synchronized, while a click still opens Local. Quantity/remove controls do not start drag. Added a Core test; suite 79/79, build 0/0, localization 0/0.
- L180: Drag noise fix. Set-editor Inventory cards and Local rows now use a drag ghost and commit the execution-order move only on drop; the grid no longer reshuffles on every MouseDrag. Required inventory uses the same ghost/target-preview and commits its persisted order on drop. Build 0/0, tests 79/79, localization 0/0; installed EAE85190.
- L181: B1.7 drag unification. Set-editor drag sessions now have an explicit surface owner (Added global/local, Inventory card/local); shared dragEntryKey cannot be claimed by two panels; hit tests in scroll views use Mouse.IsOver; state clears on tab/context change and at MouseUp. Required view keeps its own drag state, with null/icon guards. Build 0/0, tests 79/79, localization 0/0; installed 7C056230.
- L182: B1.7 drag threshold/tooltip fix. A click no longer arms a drag; all editor surfaces require 4 px of movement, and tooltips are suppressed while a drag ghost is active. Required uses the same threshold. Build 0/0, tests 79/79, localization 0/0; installed ECC68B57.
- L183: Inventory drag scroll conflict. UiScrollPane can now consume MouseDrag while a module owns the pointer, preventing panel scroll from competing with card/local drag. Added lists and Required pass the lock. Build 0/0, tests 79/79, localization 0/0; installed A6A635E8.
- L184: Root cause of panel-vs-module drag. Window.draggable uses the whole window background as a Unity drag area and wins over custom card hitboxes. Equipment tab and set editor now disable parent-window dragging; internal card/local/Required drags and scrollbar scrolling remain. Build 0/0, tests 79/79, localization 0/0; installed FC714633.
- L185: Parent window drag restored with control precedence. Equipment/set-editor windows are draggable again; Required cards register a GUI hitbox, and all drags use an 8 px threshold plus MouseDown state reset. Build 0/0, tests 79/79, localization 0/0; installed D7B8E8D4.
- L186: Soft parent-drag block. Module hover temporarily disables window dragging, then empty background restores it. Added local/global regain their control path; Required and editor ghosts require a target, so a plain click cannot leave one. Build 0/0, tests 79/79, localization 0/0; installed 0046275C.
- L187: Restored Added global/local immediate reorder path (no drag-surface chaining) while module hover suppresses the parent window; Inventory card/local keep preview/drop. Added a no-button stale-state clear and target-only ghost. Build 0/0, tests 79/79, localization 0/0; installed D7130A25.
- L188: Unified drag D1/D2. Added UiDragSession (arm/threshold/target/commit/cancel, auto-scroll hook), shared UiDragGhost floating/slot primitives, and migrated Added Global to the session. Build 0/0, tests 79/79, localization 0/0.
- L189: Unified drag D2 polish. Added Global now shows a target slot, cancels stale sessions on click/scope switch, and clears the floating ghost when the mouse is released. Build 0/0, tests 79/79, localization 0/0; installed 8A453D9B.
- L190: D2 drop fix. Added Global resolves target index by key and falls back to MoveExecutionEntry; target slot and stale-session cancellation remain. Build 0/0, tests 79/79, localization 0/0; installed 8351B5A3.

- L191: Behavior fixes moved to the active batch log (see `equipment-next-batches.md` L318): `StoresReplaced` now includes `OutfitStandStore` (no more ground drops on outfit stands), pre-work gained a dress-failure backoff plus plan budget and waits behind queued/running dress jobs, cleanup revalidates its drop list at job start, and `NoteDressFailed` is null-safe. Build 0/0, tests 91/91, localization 0/0; installed ECCECDB6164E6DF76A8ED9AA0B52B44E6913D049309A845BEDDE4B4D7410CEB7.
