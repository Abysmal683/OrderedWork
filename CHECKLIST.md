# Ordered Work — Current Checklist

Last updated: **2026-12-10**
Version: `0.3.0-alpha.339`
Automated state: build **0/0**, tests **92/92**, localization **0/0**.

This checklist is current scope only. Historical alpha-by-alpha checklists are archived at [archive/checklist-through-alpha338.md](docs/explanation/archive/checklist-through-alpha338.md).

## Automated verification

- [x] Core/profile build clean.
- [x] 92 tests pass.
- [x] EN/ES/ES-LatAm key parity.
- [x] No live clothing code, fields or tests.
- [x] Equipment plan, coverage repair and pre-work rules covered by Core tests.
- [x] One planner: `EquipmentResolver` owns execution order, compatibility and per-cell states; the editor plan is an adapter.
- [x] Catalog/set caches have documented invalidation.
- [x] `GetEntry` contract is nullable; normalization moved to load/create boundaries.
- [x] Work Control lane cache uses `ConditionalWeakTable`; `manualMaxCache` is documented as tick-scoped.
- [x] Added Global/Local, search, cell jump and global execution-order drag.
- [x] Unified EquipmentEntry/ExecutionOrder for cells, weapon and inventory.
- [x] Restored the pawn Profile inspect tab as a direct launcher for the per-pawn details.
- [x] Removed diagnostic resize/tab logs.

## Completed cleanup

- [x] Removed legacy clothing models, resolver, stores, fields, tests and keys.
- [x] Renamed `ClothingIconResolver` to `ApparelIconResolver`.
- [x] Removed the Details Overview tab and its localization.
- [x] Unified equipment override mapping.
- [x] Equipment badges use `EquipmentPlanBuilder`.
- [x] Equipment overrides appear in Overrides and refresh on pawn switch.
- [x] Removed the debug palette stress-test setting and synthetic WorkTypes.
- [x] Inventory editor UI with add/remove, quantity controls and search.
- [x] Expected weight summary with over-capacity warning; neutral editor uses a baseline colono reference.
- [x] Metadata summary and detail separated into framed panels; expected-weight row is single-line.
- [x] Detail sections per item type with quality/material preview selectors (StatRequest, no weapon Thing).
- [x] Compare gated by pin, fixed blue previous-pin target, zebra detail/material rows, info card inherits preview quality/material.
- [x] Removed the legacy `scheduleWorkOverrides` migration and model.
- [x] Renamed `PawnWorkOrder.order` to `workTypeOrder` (policy schema 4).
- [x] Shared candidate-card and local-row renderer.
- [x] Detail shows equipped stat offsets; adding apparel without a cell selects the first footprint cell and its tab.
- [x] Compare panes blue-left/green-right with value diff colors; hover preview border artifact fixed.
- [x] Summary rebuilt around the effective plan with general benefits first and body-part groups with per-piece tooltips.
- [x] Summary body cards icon + S/B/H + `+N`; compatibility via `ApparelUtility.CanWearTogether`; tab highlight moved to the tab top.
- [x] Footprints use interfering body part groups; Features section surfaces charges/ammo from `SpecialDisplayStats`.
- [x] Footprints separate direct placement from blocked cells; Features is compact per reloadable comp.
- [x] Shared effective plan with persistent green/yellow/red cell colors and feature tooltips.
- [x] Hover previews hide persistent colors; right-click a cell removes the piece from all its cells with confirmation.
- [x] Compact grid; Features covers integrated verbs/tools and DLC charged packs.
- [x] Effective plan falls back through alternatives; group move keeps a piece's cells together.
- [x] Fixed summary crash on non-damaging verb projectiles; catalog body used; WorkType execution order preserved.
- [x] Features is one compact card per item; blocked alternatives keep their red cells under the fallback.
- [x] Cell alternatives count shows from 2 onward, bottom-left; execution order `#N` stays top-left.
- [x] Removed stale clothing/Overview references from current guides.
- [x] Archived historical clothing and policy design docs.

## Runtime pending

Use [validate-equipment-runtime.md](docs/how-to/validate-equipment-runtime.md) for the full protocol.

- [ ] In-game smoke test after the clothing/Overview cleanup.
- [x] Old save anchor without `mapUniqueId` binds once on load; a destroyed/missing anchor is pruned.
- [x] Anchors behave correctly across maps.
- [x] Two incompatible anchors raise a persistent alert naming both; the General setting hides it.
- [x] Anchor areas draw only while selected, bright green normally and orange for conflicting anchors, without debug.
- [x] The anchor gizmo shows active/inactive state correctly.
- [x] Default search radius is 16 and the area/beacon-style drawing is visible.
- [ ] Wall-aware anchor/work search stops at walls and closed doors, but works outdoors and in open rooms.
- [ ] Anchors in separate/enclosed rooms do not trigger the overlap alert.
- [x] Activating an anchor opens the combined config; X/Esc restores prior values and cancels a just-activated anchor.
- [x] The combined radius slider previews live; Accept saves, Default applies defaults, and WorkType drag-painting works with a rejection message for empty.
- [x] `Search anchors...` shows icon, group, WorkTypes, tooltip and border; selecting a row jumps; coordinates are absent.
- [x] `Next active anchor` cycles/wraps, and the debug rings show every top-N center.
- [x] `Anchors explored` changes the top-N ranked anchor search without limiting how many anchors exist.
- [x] Overlap warnings use the effective radii and still ignore separate rooms.
- [x] With Simple Sidearms and the setting on, Ordered Work stops all primary hand jobs; Sidearms chooses weapon/tool; explicit Sidearms intent wins.
- [x] With Simple Sidearms disabled, the base Ordered Work equipment behavior loads and runs.
- [x] Without Sidearms, the work-tool pass wins before forced/mandatory/tag during work, keeps a qualifying tool, upgrades to a better relevant-stat tool, and uses the dynamic `StatIndex` stats; forced primary resumes after work.
- [x] Normal cooking does not select a butcher cleaver for butchery-only stats; butcher jobs still do.
- [ ] Autonomy does not replace a work tool while mining/crafting/building; work-tool and anchor diagnostics appear in `Equipment / anchors`.
- [x] Anchor centers outside the pawn's search/vision radius are not selected unless whole-map is explicit.
- [ ] Casual/other set dressing skips anchors and uses pawn-local vision or whole-map per the setting; WorkType dressing still uses anchors.
- [x] The anchor search margin grows only the candidate range (16→32 at 100%), measured by actual path distance, without changing pawn or anchor areas.
- [x] Pre-work runs for queued work jobs and inserts equipment before the work job, so the first work tick has the planned tool/weapon.
- [x] Opt-in melee/unarmed hunting starts a designated hunt, promotes the WorkType Hunting primary, and falls back to an inventory ranged weapon.
- [x] Tool-in-hand rendering: discarded as a visual limitation; equipment.Primary changes correctly but no clean render hook exists.
- [x] Pre-work dressing before an allowlisted job.
- [ ] Interrupt a dress job and confirm remaining dress jobs are removed.
- [ ] Equip Now / autonomous Equip Now releases non-required inventory; required plan entries remain.
- [ ] With PUAH installed, non-required items are marked and unloaded by PUAH without duplicate haul jobs.
- [ ] Without PUAH, cleanup walks to a compatible anchor/storage cell and places the stack directly; no-storage falls back to ground.
- [ ] Items are distributed across free accepted storage cells; anchor exhaustion falls back map-wide.
- [ ] Pre-work cleanup runs without PUAH and leaves required items; PUAH pre-work remains a plain handoff.
- [ ] Pre-work skips dressing when the work target is already reserved; cleanup walks into reserved stockpile zones, storage buildings, or compatible mannequin/bookcase containers and places directly, not at the pawn's feet.
- [ ] Reservation release does not throw when a target/map is missing.
- [ ] Replaced worn pieces are released after dressing; a stale PUAH type without the pawn comp falls back to the own cleanup path.
- [ ] Cleanup is limited to one attempt per pawn per 2500 ticks and at most 16 items per pass; no cleanup loop or FPS collapse.
- [ ] Copy/paste anchor page transfers radius, cleanup switch and WorkTypes; inactive anchors can be configured from right-click.
- [ ] A cleanup-only basket and a pure WorkType anchor do not warn; two baskets or intersecting WorkTypes do.
- [ ] Queued pre-work does not duplicate the work job or overflow the queue.
- [ ] WorkType items are never thrown when no compatible anchor exists; busy/drafted/forced states skip.
- [ ] `Allow cleanup drops at this anchor` persists and is used only for non-WorkType items.
- [ ] Anchor Accept rejects an empty WorkType list when cleanup drops is off; Default saves all WorkTypes; X/Esc discards.
- [ ] PUAH unload is queued after the dress jobs, not before.
- [ ] Biocoded items do not satisfy Required/stock for another pawn; their owner appears in Actual/Primary/Required tooltips.
- [ ] `TakeInventory` final-step behavior.
- [ ] Equipment gizmo left-click equips now; right-click radius/whole-map and the pawn Equipment tab.
- [ ] Pawn inspect-pane `Profile` tab is visible and opens the per-pawn details.
- [ ] Mannequin toggle leaves Detail without a metadata error; the compact portrait header fits.
- [ ] Pawn Equipment workspace: three columns (Cells/Weapons | Addable/Summary | Sets), framed sections, no overlap.
- [ ] Cells shows worn/planned, layer combo matches editor groups, smaller cells, click/Shift-click selection.
- [ ] Addable shows apparel and weapons with nothing selected; cell selection filters apparel; primary selection filters weapons; material picker lists all game materials.
- [ ] Exact-copy click queues Wear or Equip and reports the job; the queued copy disappears from Addable while pending.
- [ ] Summary shows armor/features/body groups and no weight row.
- [ ] All WorkType-assigned sets are listed; the active WorkType row shows Active.
- [ ] Set role lists show assigned sets only, zebra rows, read/handle tooltips, searchable `+` picker, drag reorder, right-click remove.
- [ ] `Equip now` uses all assigned roles, does not cancel a working pawn, and leaves vanilla behavior when there is no plan.
- [ ] Addable and Summary scrollbars drag independently; wheel works in both.\n- [ ] Addable hover outline works; queued copies disappear; grabbed/reserved copies vanish immediately.\n- [ ] Weapons has no material selector; primary right-click opens before card input.\n- [ ] Lock label names the equipment and cancels its tracked wear/equip job.\n- [ ] Compact header shows comfort range, active WorkType/set, worn/forced/plan counts; the weight bar is removed.\n- [ ] Weapons and Inventory share the row under Cells; inventory squares reflect real carried contents and drag order.\n- [ ] Forced state stays in sync with the policy menu.\n- [ ] Cell right-click always lists inventory/ground (disabled if no worn) and lock/unlock; forced items outside policy get a cell/L; removal queues vanilla jobs and inventory transfer completes after removal.\n- [ ] Primary right-click moves to inventory/drops; inventory right-click equips one weapon and includes carried items.\n- [ ] Summary is actual worn gear (no planned scarf lie) and shows source apparel icons.
- [ ] Section backgrounds/scroll areas fit; no stray scrollbar with few rows.
- [ ] Workspace strings are localized in EN/ES/ES-LatAm.
- [ ] Short list/card rows with two lines remain readable (no clipped descenders).
- [ ] WorkType palette Assign/Reassign/Unassign/Create/Open editor.
- [ ] Equipment overrides: remove one, clear all, switch pawn.
- [ ] Common Sense coexistence.
- [ ] Load an old save and confirm removed clothing fields do not break loading.
- [ ] Save/load with policy schema 4 (`workTypeOrder` rename).

## Deferred features

- [ ] Workstation/home anchor for remote work.
- [ ] Non-urgent doctor allowlist.
- [ ] Growing cooldown.
- [ ] Bulk zone and multi-pawn editing.
- [ ] Advanced equipment layout, custom reservations.
- [ ] Assigned-workbench priority and `Sort by WorkType`.
- [ ] Shared Core extraction for medicine.
- [ ] Equipment mannequin preview: dressed pawn and hologram footprint overlay.

## Non-goals

- No runtime `WorkGiverDef` cloning.
- No zone creation; only existing allowed areas.
- No parallel schedule/apparel/area systems.
- No full compatibility while replacing the vanilla Work tab.
- No global shared core with a future medicine mod until the current modules are separated.
