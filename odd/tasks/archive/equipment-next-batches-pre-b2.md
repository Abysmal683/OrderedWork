# Equipment — cleanup and next feature batches

Branch: `feat/equipment-v1`
Baseline: `87d5879`; build 0/0; tests 79/79; localization 0/0.
Runner: `pwsh scripts/verify.ps1`.
Status: planning only. No code changes in this document.

## Specs

- S1: Batches B0 and B1 are **behavior-preserving**. They may move, rename,
  split, document or deduplicate code; they must not add or remove a user
  feature, change a UI state, change a persisted schema or change a localized
  string.
- S2: B0 and B1 keep the current 79-test behavior. New tests may only pin
  existing behavior; no expected value may change to make a test pass.
- S3: B0 owns inventory composition. One plan model is authoritative for the
  Required view, execution and the future gizmo/autonomous paths.
- S4: B1 owns general workspace cleanup. It must reduce duplicate state and
  file size without changing output.
- S5: Set groups (B2) start only after B0/B1/B1.5 close. Group composition must
  use the B0 plan contract; it must not add a second resolver.
- S6: The gizmo (B3) is an action layer over the B0/B2 plan contract. It must not
  rebuild equipment logic.
- S7: Autonomous execution (B4) is last. It reuses the same plan and action
  facade; it must not scan the whole map per frame or bypass `Dynamic`/`Fixed`,
  draft, mental-state or forced-job rules.
- S8: Every batch updates its documentation and records verification evidence
  in this file and the relevant reference docs.
- S9: Required inventory has one cell per Def. A set contribution and a pawn
  override for the same Def merge into that cell; they never create a second
  cell.
- S10: The final required order is persisted per pawn in
  `PawnWorkOrder.inventoryOrder`. It is the order used by the Required view and
  by inventory execution/search. A saved order is preserved; new Defs are
  appended; removed Defs are pruned; a Def that reappears is appended again.
- S11: Ordering never blocks progress. If the first Def has no reachable stock,
  the next Def is still attempted. Missing stock is skipped, not turned into a
  permanent blocker.

## Tasks

### B0 — Inventory plan simplification (behavior-preserving)

**Goal:** remove inventory composition logic from the UI and expose one read
model for every consumer.

- B0.1 Introduce `InventoryPlanEntry` with one row per Def:
  `DefName`, `FromSets`, `Delta`, `Target`, `Mode`, `Forbidden`.
- B0.2 Make `EquipmentPlan` expose an ordered `InventoryEntries` view built by
  the resolver. Keep the existing dictionaries only as temporary adapters until
  all consumers migrate.
- B0.3 Move `PruneOrphanInventoryOverrides` out of
  `Dialog_WorkControlDetails.Equipment.Pawn.Inventory.Expected.cs` into a
  planner/normalization service. The UI must not mutate `equipmentOverrides`
  while drawing.
- B0.4 Have the Required view read `InventoryEntries`; remove its local
  `sets + delta` recomputation and `Math.Max` duplicate.
- B0.5 Preserve exactly: signed delta, set-driven zero visibility, positive
  custom target, zero/negative orphan pruning, `Dynamic`/`Fixed`, draft gate.
- B0.6 Add characterization tests for: positive delta, negative delta, target
  zero with set, target zero without set, orphan negative/zero pruning and
  positive custom target survival.
- B0.7 Update `docs/reference/equipment-vanilla-api.md`,
  `docs/reference/equipment-assignments.md`,
  `docs/how-to/use-pawn-equipment-tab.md` and this file.

**Acceptance:** identical UI and execution behavior; 79 existing tests stay
green plus new characterization tests; `verify.ps1` 0/0, localization 0/0.

### B1 — General cleanup and simplification (behavior-preserving)

**Goal:** reduce duplication and file inflation without changing behavior.

- B1.1 Split the Required/Inventory code by responsibility:
  - rendering;
  - override mutations and picker;
  - read-model consumers.
- B1.2 Extract one shared inventory action helper for `+/-`, mode changes,
  override removal and quantity-step tooltips. The set editor and pawn view
  must use the same helper.
- B1.3 Remove dead code, unused usings, stale keys only when the verifier proves
  they are unused, and duplicate `Touch`/normalization paths.
- B1.4 Keep the current partial split bounded: no new feature files; each
  extracted file has one responsibility.
- B1.5 Add file-size/ownership notes to
  `docs/explanation/equipment-technical-debt.md`.
- B1.6 Do not touch the full snapshot redesign, set-group semantics, gizmo
  behavior or autonomous execution.

**Acceptance:** no user-visible behavior change; tests 79+ characterization;
localization keys and UI strings unchanged; `verify.ps1` 0/0.

### B1.5 — Required inventory order

**Goal:** let the player decide which required Def the pawn searches for first,
without creating duplicate cells and without changing composition counts.

**Ordering contract:**

1. Composition first merges every active set and pawn override by Def.
2. The resulting target is rendered in `PawnWorkOrder.inventoryOrder`.
3. Saved order wins. Existing Def positions are never reset by a plan refresh.
4. A new Def is appended after the current list:
   - override-only Defs in override order;
   - then set-contributed Defs in active-set/execution order. The set is the
     last source, as requested.
5. A Def already present keeps its position and its count is summed.
6. A Def with no set contribution and no positive override is removed from the
   order; if it reappears later it is appended again.
7. Drag/reorder in Required writes the final order; it is saved with the pawn,
   not with the set and not only in the window session.
8. Inventory execution walks the ordered entries; each Def uses the existing
   quality/durability/material/distance stock search.

- B1.5.1 Add `inventoryOrder` to `PawnWorkOrder` with scribe/default
  normalization (unique, non-empty Def names).
- B1.5.2 Add a pure ordering helper:
  `MergeInventoryOrder(saved, overrideDefs, setDefs, activeDefs)`; append
  override-only Defs first and set-contributed Defs last, preserve existing,
  prune inactive.
- B1.5.3 Make `EquipmentPlan.InventoryEntries` follow that order; use the same
  ordered list for the Required view and `AddInventoryJobs`.
- B1.5.4 Make Required cards drag-reorder with the shared card/grid geometry;
  persist on drop, not per-frame.
- B1.5.5 When a Def is added from the generic picker, append it only if absent;
  otherwise use the existing cell and increment the override.
- B1.5.6 Add pure tests for merge, append, preserved position, removal and
  reappearance, missing-stock continuation and execution order.
- B1.5.7 Remove or isolate the old session-only Actual inventory drag if B1
  identifies it as dead; do not present it as persisted ordering.
- B1.5.8 Update `docs/reference/equipment-assignments.md`,
  `docs/reference/equipment-execution.md`,
  `docs/reference/policy-data.md`,
  `docs/how-to/use-pawn-equipment-tab.md` and this file.

**Assumption to confirm before implementation:** saved entries and custom
override entries keep their positions; newly discovered set entries are
appended after them. If a different precedence is wanted, change only the
`MergeInventoryOrder` contract and its tests.

**Acceptance:** no duplicate cells for a Def; drag order survives close/reopen
and save/load; execution queues the ordered Defs; missing stock never blocks a
later Def; tests pass and docs describe the saved order.

### B1.6 — Set editor inventory order parity

**Goal:** make the set editor's Inventory cards and `Added → Local` inventory
rows share one order.

- B1.6.1 Canonical order is `EquipmentSet.ExecutionOrder`; cards are rendered
  in that order, with any inventory entry missing from it appended in
  `set.Inventory` order.
- B1.6.2 Dragging a card shows a ghost target mark and commits the execution
  entry move on drop; the grid does not reshuffle during pointer movement.
- B1.6.3 Dragging a local inventory row uses the same preview/drop behavior; the
  card grid follows after the drop.
- B1.6.4 A plain click still opens the local inventory context. Dragging from a
  card does not require opening the local view.
- B1.6.5 `+/-` and right-click remove areas do not start a card drag.
- B1.6.6 Add a pure execution-order test for inventory card order; update the
  set-editor inventory docs.
- B1.6.7 No change to set storage, resolver semantics, pawn Required order or
  execution job order outside what `ExecutionOrder` already controls.

**Acceptance:** cards and local rows always agree; click opens local; drag in
either surface updates both; no drag begins from a quantity/remove control.

### B1.7 — Drag state unification and hit-testing

**Goal:** remove the remaining drag conflicts between the pawn Required view,
the set-editor Inventory cards, Added rows and Local rows.

**Rules:**

- One dialog owns one active drag session at a time.
- Hit tests inside scroll views use `Mouse.IsOver(rect)`, not raw
  `Event.current.mousePosition` against local rects.
- The source surface owns the session: another panel may not start, move or
  clear it.
- The drag is reset on `MouseUp` even when the owning panel/list is not drawn.
- Only the owning surface commits on drop.
- No shared `dragEntryKey` across Added-global, Added-local and Inventory.

**Tasks:**

- B1.7.1 Introduce one explicit drag-session object/state per surface.
- B1.7.2 Route Required card drag, set-editor card drag, Added/Local row drag
  through their own session.
- B1.7.3 Replace raw pointer-vs-local-rect checks inside scroll views with
  `Mouse.IsOver`.
- B1.7.4 Clear all drag sessions on context/tab/view change and on close.
- B1.7.5 Add a manual test matrix: card→card, row→row, card→row, no-target drop,
  view switch mid-drag, scroll offset, modal close.
- B1.7.6 Update set-editor and pawn-tab how-to docs.

**Acceptance:** exactly one ghost; no stale tooltip; no drag starts from a
quantity/remove control; drop is the only point that commits order.

### D1-D5 — Unified drag system

The detailed contract and task list live in
[`equipment-drag-system.md`](equipment-drag-system.md). It must run before more
drag patches: one session per dialog, shared floating/slot ghost, surface
adapters, temporary parent-window lock and edge auto-scroll. Work Control is the
reference; migrate Added Global first (D2), then editor surfaces (D3), Required
(D4), and finally Work Control/other lists (D5).

### B1.8 — UI density and `if` cleanup

Deferred quality batch; behavior-preserving.

- Split `DrawCells` (currently >200 lines) by grid, cell and tooltip.
- Split `Dialog_EquipmentEditor.Added.cs` by scope/row/commit.
- Replace repeated `kind == "..."` branches with enums/switch where safe.
- Replace repeated `List.Contains` dedupe with `HashSet`.
- Resolve `ThingDef` once per plan/view model instead of per-frame; carry it in
  `InventoryPlanEntry`.
- Cache the pawn header weight by inventory/equipment version or a bounded tick.
- Cache tooltips and formatted strings by plan/inventory version.
- Keep the current test suite and UI behavior unchanged.
- Update file ownership notes and the drag/UI docs.

### B1.9 — Detail tab parent-drag parity

Apply the temporary module-hover drag suppression to the two Detail tabs that
still disable the whole parent window (`Work` and `Schedule`) instead of leaving
the window non-draggable. The parent remains draggable from empty background;
rows/cards suppress it only while the pointer is over an interactive region.

- B1.9.1 Identify the interactive rectangles in Work and Schedule.
- B1.9.2 Replace permanent `draggable=false` with hover/module suppression.
- B1.9.3 Verify tab clicks, row drags, scrolling and empty-background window drag.
- B1.9.4 Document the pattern in the UI/drag guide.

### B1.10 — Equipment naming normalization

**Timing:** after D5 and before B2. Do not rename during D3/D4 while drag
surfaces are still moving; wait for the drag contract to settle so the rename
does not create merge churn.

**Goal:** make names searchable and domain-consistent without changing saves,
serialized keys, UI labels or behavior.

**Canonical vocabulary:**

```text
ApparelCell / ApparelCells   clothing body/layer cells
Primary                      weapon/tool/primary-equipment context
Inventory                    inventory cards/local/required
Pawn                         per-pawn surface
SetEditor                    set editor surface
AddedGlobal / AddedLocal     editor-visible scopes
Available                    candidate pool
```

**Mapping rules:**

- Internal/UI names may become `ApparelCells`, `Primary`, `InventoryCards`,
  `InventoryLocal`, `PrimaryContext`.
- Keep persisted identifiers unchanged: `EquipmentSet.Cells`,
  `PrimaryEquipmentAlternatives`, `Inventory`, Scribe keys, JSON schema and
  localization keys.
- Do not rename serialized `EquipmentEntryKind` values without a separate
  migration; prefer internal aliases/comments.
- `Added` and `Available` remain views, never category names.
- Use `Pawn`/`SetEditor`; do not introduce `Personal`.

**Tooling:**

1. Run `codegraph sync -q <repo>` before and after edits.
2. Use `codegraph query`/`codegraph explore` for symbols, `codegraph callers`
   for references, and `codegraph impact`/`affected` for rename blast radius.
3. Use `rg` only for strings, serialized keys, localization and docs that
   CodeGraph does not index.
4. Run `pwsh scripts/verify.ps1` after each coherent rename group.
5. Update `docs/reference/equipment-naming.md` and the file ownership notes.

**Acceptance:** no serialized data/UI text change; build 0/0; tests 79/79;
localization 0/0; old names remain only as documented compatibility aliases.

### B2 — Set groups

**Goal:** add explicit group composition without changing existing flat role
fallback.

- B2.1 Define group identity, membership, order and active-group rules.
- B2.2 Compose active sets through the B0 plan contract; preserve existing
  `Mandatory`/`Emergency`/`Principal`/`WorkType` behavior when no group is used.
- B2.3 Editor/assignment UI for groups; save schema migration and round-trip
  tests.
- B2.4 Documentation: assignments, execution, policy data, use guide and
  runtime checklist.

**Acceptance:** existing sets work unchanged; group composition is visible and
tested; one resolver, no duplicate plan path.

### B3 — Equipment gizmo

**Goal:** make the gizmo a thin action layer over the shared plan.

- B3.1 Reuse the same plan/action facade as the tab and execution service.
- B3.2 Keep multi-selected pawn behavior, radius/whole-map actions and open-tab
  behavior.
- B3.3 Show a concise current plan/group summary and disable impossible actions.
- B3.4 No autonomous scheduling here.

**Acceptance:** gizmo and tab produce identical jobs for the same pawn/plan;
no duplicated selection or job logic.

### B4 — Autonomous execution

**Goal:** let assigned pawns prepare equipment without a manual gizmo.

- B4.1 Define trigger, cooldown/hysteresis and allowlist; no per-frame map scan.
- B4.2 Reuse the B0/B1.5/B2 plan and B3 action facade.
- B4.3 Respect drafted, mental state, player-forced jobs, reservations and
  `Dynamic`/`Fixed`.
- B4.4 Add settings, debug evidence, runtime checklist and failure recovery.
- B4.5 Tests: trigger gates, cooldown, no-plan, no-stock and draft/mental-state
  exclusions.

**Acceptance:** autonomy is opt-in, bounded, observable and cannot loop.

## Log

- L1: Batch plan created after the signed-inventory fix. B0 and B1 are
  behavior-preserving; B2/B3/B4 are ordered feature batches. Baseline
  `87d5879`, build 0/0, tests 79/79, localization 0/0.
- L2: Required inventory order added as B1.5, after cleanup and before set groups. The target behavior is one cell per Def, summed set/override contributions, saved per-pawn order, set additions appended to existing list, drag persisted, and execution/search following that order. The actual session-only Actual inventory drag is explicitly not the model.
- L3: B1 started and closed for its structural scope. Actual inventory split into data/action partials; Required mutation actions moved to their own partial; orphan pruning moved out of the rendering file; the dead session-only Actual drag path and its fields were removed; shared UiQuantityStep remains the only quantity modifier. Build 0/0, tests 79/79, localization 0/0. B0 (plan read model) and B1.5 (persisted order) remain.
- L4: B0 first pass. Added InventoryPlanEntry and EquipmentPlan.InventoryEntries; Required now reads that list. Orphan pruning moved to EquipmentInventoryPruner during plan build. Set saves/deletes now increment EquipmentSetStore.Version; Dialog_WorkControlDetails invalidates its sets and pawn-plan caches when the version changes, so closing the set editor refreshes the pawn view immediately. Build 0/0, tests 79/79, localization 0/0. B1.5 order and full B0 cleanup remain.
- L5: B1.5 closed. Added persisted PawnWorkOrder.inventoryOrder, pure EquipmentInventoryOrder.Merge/OrderEntries, plan-builder ordering (saved first, override-only next, set last), Required card drag, and execution iteration over InventoryEntries. Missing stock remains skip-and-continue. Added an order test; suite 79/79. Build 0/0, localization 0/0.
- L6: B1.6 closed. Set editor Inventory cards now render in ExecutionOrder; dragging a card or a Local row moves the same execution entry, and a plain card click still opens Local. Quantity/remove controls do not start a card drag. Added an inventory execution-order test; suite 79/79. Build 0/0, localization 0/0.
- L7: Drag noise fix. Required and set-editor inventory drags now show a ghost, mark the target, and commit only on drop; no reorder occurs during MouseDrag. Set-editor card and Local drags share the same execution-order move. Build 0/0, tests 79/79, localization 0/0.
- L8: B1.7 drag unification. Added one EditorDragSurface owner for Added-global, Added-cell, Added-alternative, Inventory-card and Inventory-local drags; hit tests inside scroll views now use Mouse.IsOver, and all editor drag state clears on context/tab change and at MouseUp. Required drag keeps its own state. Build 0/0, tests 79/79, localization 0/0; installed 7C056230.
- L9: B1.7 follow-up. Drag now requires a 4 px movement threshold, so a click cannot arm a move; tooltips are suppressed while a ghost is active; editor and Required ghost/commit paths use the moved state. Installed ECC68B57; build 0/0, tests 79/79, localization 0/0.
- L10: Scroll-drag lock. UiScrollPane now accepts lockDrag and consumes MouseDrag before the scroll view while an editor or Required drag is active. Editor card/local boards and Added lists pass that flag. Installed A6A635E8; build 0/0, tests 79/79, localization 0/0.
- L11: Parent-window drag fixed. Window.draggable makes the whole window background a Unity drag area; because custom cards are not GUI controls, the parent won. Equipment now sets draggable=false for the Equipment tab, and Dialog_EquipmentEditor is non-draggable while it owns internal drags. Scroll-page drag remains available through the scrollbar.
- L12: Parent drag restored. Window dragging is enabled again for Equipment and the set editor. Custom Required cards now register a Widgets.ButtonInvisible hitbox so GUI controls win precedence over GUI.DragWindow; editor cards/local rows already use UiCard controls. Threshold raised to 8 px and drag state clears on every new MouseDown. Installed D7B8E8D4.
- L13: Parent drag made temporary. Both dialogs start with draggable=false and restore it only when the pointer is over empty background and no module drag is active; module hover zones cover cells, Added rows, Inventory cards/local and Required cards. Added drag control path is restored, and ghosts now require a real target. Installed 046275C; build 0/0, tests 79/79, localization 0/0.
- L14: Added drag restored to its pre-surface immediate path while keeping module hover suppression; Inventory card/local keep preview+drop. Ghost now requires a target and stale state clears when the mouse button is not held. Installed D7130A25; build 0/0, tests 79/79.
- L15: D1/D2 dragged the first surface onto the new session. UiDragSession/UiDragGhost added; Added Global uses preview/drop through the session. Tests 79/79, build 0/0, localization 0/0.
- L16: D2 pilot polished: target slot drawn in Added Global, session cancels on new MouseDown/unheld mouse and on Global/Local toggle. Installed 8A453D9B; build 0/0, tests 79/79.
- L17: D2 target index robustness: dropped Added Global rows now resolve target by key and fall back to entry move. Installed 8351B5A3; build 0/0, tests 79/79.
- L18: D2 diagnostics enabled by user preference: session begin/hover/drop/cancel and Added Global move result are logged. Installed DED5BA2; build 0/0, tests 79/79.
- L19: D2 log diagnosis: begin/hover occurred, drop did not; !Input.GetMouseButton was clearing the session. Removed that cancel path and made a distinct Hover activate the session. Installed 69AB7463; build 0/0, tests 79/79.
- L20: D2 insertion-side polish: Added Global now distinguishes before/after by row midpoint, draws an insertion marker and adjusts the drop index. Installed 6CCB0E51; build 0/0, tests 79/79.
- L21: D3 first slice: Inventory cards and Inventory Local migrated to UiDragSession; target/ghost/drop shared, old card fields removed. Added Local and alternatives remain. Installed 65ED7AA3; build 0/0, tests 79/79.
- L22: D3 insertion polish: Inventory Local uses above/below insertion and index adjustment; inventory cards use target-card highlighting. Added Local and alternatives remain. Installed F8933B2A; build 0/0, tests 79/79.
- L23: D3 weapon alternatives migrated to the shared session with insertion side; cell/grouped alternatives remain. Installed 3598D262; build 0/0, tests 79/79.
- L24: D3 cell alternatives migrated to the shared session; grouped alternatives remain. Installed E51B883E; build 0/0, tests 79/79.
- L25: D3 grouped alternatives migrated; physical gap and legacy cleanup remain. Installed FDC619B6; build 0/0, tests 79/79.
- L26: D3 surfaces/legacy cleanup complete; Added Global has a real gap slot, other lists still use lines. Installed 5C9B5E19; build 0/0, tests 79/79.
- L27: Apparel drag indicator config: gap vs line, corrected VisualIndex and neutral slot color. Installed 61931350; build 0/0, tests 79/79.
- L28: Gap/line preference applied to Inventory Local and Added Local Weapon/Cell; grouped remains line-based. Installed A51070BC; build 0/0, tests 79/79.
- L29: Gap/line corrected across Inventory Local and Added Local Weapon/Cell: VisualIndex set, line suppressed in gap mode, target highlight disabled in gap mode. Installed 43FAED6C; build 0/0, tests 79/79.
- L30: D3 grouped gap closed; all list surfaces now gap/line configurable. Installed 5608E5A7; build 0/0, tests 79/79.
### DR0 — Drag reset (active)

Branch: eat/equipment-drag-reset from 7b5fd0.

The drag UI was overgrown: pending source, source, target, Armed, Active,
per-surface fields, click controls and two visual models. DR0 replaces it with
the truth/visuals contract in docs/explanation/equipment-drag-model.md.

- DR0.1 Keep one DragIntent owner per dialog: Idle / Pending / Dragging.
- DR0.2 Target selection is one computation shared by the visual and commit.
- DR0.3 Floating icon follows the pointer; destination line/gap is a projection.
- DR0.4 Pilot Added Global; click, double click, drag, cancel, drop.
- DR0.5 Migrate Local/cards; then Required.
- DR0.6 Delete obsolete state and re-run the manual matrix.
- DR0.7 Record evidence and remove temporary logs after confirmation.
### DR1 — Drag API consolidation

After the current row and card surfaces validate:

- Introduce UiDragSource, UiDragTarget, UiDragResult records.
- Replace multi-out Complete with TryComplete(out UiDragResult).
- Move every Apply...Drop to accept the result object.
- Remove old overloads and UiDragSession.
- One system only: no index-only and key-only paths.
- Add tests for click, target, cancel, stable keys, filtered lists and
  insertion at first/middle/last.
## B2 confirmed model — functions and tags

Confirmed with the user; planning notes only.

- A **tag** is the set/capa: it declares apparel cells and alternatives.
- A **function** is the fixed priority layer: Mandatory, Emergency, Work and
  Default (renamed from Principal). Forced remains the player lock above all.
- WorkType owns exactly one tag. Mandatory, Emergency and Default may own
  multiple tags. Tags are reusable across functions and are not exclusive.
- Fixed priority: Forced > Mandatory > Emergency > Work > Default > Vanilla.
- Resolution order: function, then tag order, then the tag's global execution
  order, then the local alternative order.
- A higher layer claims cells first; lower layers only fill free cells. Tags
  can displace vanilla/non-tag worn apparel. Displaced apparel drops on the
  ground; vanilla re-evaluates free cells later. Never replace a better
  quality/durability piece with a worse one.
- Vanilla `ApparelPolicy` is read-only permission. Ordered Work must not
  overwrite it. With no tags vanilla owns everything; with tags it owns only
  free cells.
- Cell states: green filled, yellow reserved by another footprint, gray free.
  Blue is editor-only alternative information; it is not an equip state.
- Tag status: Complete = every desired direct cell has a piece from that tag
  (primary, secondary or alternative); Contributing = some pieces; Inactive =
  no pieces. Blocked/yellow cells can make a tag incomplete when no
  alternative avoids the block. Higher layers covering a cell do not make a
  lower tag complete.
- Emergency v1: active while the target pawn is drafted or a per-selected-pawn
  gizmo enables it. Idle auto-dress, search range and no-autonomous-combat are
  B4 behavior, not B2.
- Candidate pipeline: ApparelPolicy → search area prefilter → valid footprint
  → durability threshold → quality → distance tie-break. Distance must not
  let a worse nearby piece beat a better distant one.
- Naming: UI/docs first: Set → Tag/Capa, Role → Función, Principal → Default.
  Keep save/JSON compatibility; rename code later with aliases if needed.
- Implementation gaps: completion measurement including yellow/blocked cells;
  worn baseline/displacement; quality/durability ordering in stock search;
  vanilla displacement/drop; emergency gizmo; naming migration.
- L31: B2.1 first slice: added EquipmentTagAnalysis/tag status (Complete/Contributing/Inactive), surfaced status on assigned set rows, renamed Principal UI label to Default, and ordered stock candidates by quality/durability before distance. Build 0/0, tests 81/81, localization 0/0, installed A2E4E9FD.
- L32: B2 stock/replacement pass: ApparelPolicy filters candidates; protection stats (sharp/blunt/heat) sort before quality; durability alone no longer causes replacement; forced apparel cells are excluded from Equip now. Build 0/0, tests 81/81, installed D7A95A6E.
- L33: Fixed assigned role binding: Mandatory/Emergency/Default sets are cloned with the assignment role instead of the saved set role; WorkType already did this. Build 0/0, tests 81/81, installed 1DDD04B8.
- L34: Documentation synced with B2 implementation: execution flow (policy/protection/forced/forced jobs), assignment role binding, tag status, Default naming and vanilla API boundaries.
- L35: Worn overlap guard: Equip now compares a selected candidate against every worn apparel piece sharing its cells; a better/equal worn piece blocks the Wear job. Build 0/0, tests 81/81, installed BA0BC7BB.

## Weapon candidate scoring — decisions and open choices

Decided:

- The tag/alternative list chooses the weapon Def; stats never promote a different Def.
- Only copies of the selected Def are compared.
- Sources: primary in hand, pawn inventory, then ground. Read worn/hand and inventory first; ground is last.
- Forbidden is a hard gate for automatic equipping, including worn/hand and inventory.
- Material/quality feed the real stats; do not double-weight them in the score.
- Winner tie-break: quality, durability, source (hand/worn > inventory > ground), distance.
- Ranged score uses burst count, damage, warmup/cooldown, accuracy, AP and range.
- Melee score uses `MeleeWeapon_AverageDPS`.

Open weighting choices:

1. Ranged: DPS only, DPS + accuracy, or DPS + accuracy + AP/range. Recommended: DPS + accuracy, AP/range as secondary.
2. Whether a weapon already in hand wins ties regardless of an equal-stat inventory copy. Recommended: yes, to avoid unnecessary jobs.
3. Whether AP should outweigh raw DPS against armored targets. Deferred until an armor-aware target model exists.
4. Whether range should be a gate for ranged tags (e.g. minimum range) or only a score factor. Recommended: score factor for now.

## Forced primary weapon and inventory ghost — open design

- Store weapon force on `PawnEquipmentOverride` as `forced_primary` by DefName, not on the map Thing; a Thing lock is lost when dropped/swapped.
- Float menu: Force primary weapon / Unforce primary weapon.
- Equip now checks the forced primary before tags; if already held, do nothing; if missing, report instead of silent tag fallback.
- Inventory required should expose Target, Carried and matching Equipped counts. Recommended: a matching hand weapon counts as a ghost available copy, so Target 1 does not require a second item; set Target 2 to keep a spare in inventory.
- Execution subtracts carried + matching equipped from Target and never moves the equipped weapon into inventory.
- Open: Def-level force vs exact-Thing force; hand ghost counts toward required target vs separate display only; whether unforced weapons can be auto-dropped by tag changes.

## Primary across tags and E/C badges — proposed

- One hand primary: highest-priority function/tag wins, Forced first.
- Lower-priority tags keep their effective selected primary as an inventory reserve (C), not every alternative.
- Reserve is only the lower tag primary/first entry; secondary alternatives never become a reserve. A per-tag switch `Reserve primary when a higher primary exists` controls whether the tag contributes one target. Default is open; the player must see whether it is reserving.
- E is an availability projection, not a target by itself. First explicit increment from E establishes target 1, not 2. C is a carried thing in the carry tracker, never an inventory reserve. Living carry only Drop/Info.
- Each lower tag contributes one reserve; the same Def across three tags means target count 3, not one.
- E = equipped primary ghost row; C = carried reserve. Target 1 is satisfied by E; Target 2 requires a carried spare.
- Open: whether E/C appears in actual inventory as well as Required; whether reserve applies automatically to all lower tag primaries or only tags with an inventory requirement; whether a matching forced weapon may upgrade to a better copy of the same Def.

## B2 integration order and simplification review

Order before new feature work:

1. Reconcile stale batch docs: DR0/DR1 and D1-D5 describe the old drag state; mark superseded by the current UiDragState/UiDragResult contract. B1.8/B1.9/B1.10 remain separate, paused work.
2. Add the inventory read model fields needed by both UI and execution: `Tags`, `Override`, `Target`, `Carried`, `Equipped`, `HasDemand`. Keep target math in one place.
3. Unify stock source/filter order: def index, cheap properties, area, policy, reserve, score, reach. Rename the misleading `FindAvailableInventoryThings` to a map-items-to-haul helper.
4. Split `BuildDressJobs` into plan, apparel source selection, primary source selection and inventory jobs. No behavior change in the split commit.
5. Implement E/C projections and the per-tag primary reserve switch against the read model.
6. Implement forced primary fallback B: if no forced copy exists, let the tag plan fill the hand temporarily; keep the force pending.
7. Add tests and docs for each slice.

E mode slot: when an equipped primary has no tag/override demand, Required shows E only (primary menu), never Dynamic/Fixed. When demand exists, show the normal Dynamic/Fixed row and count E as available.

Open: reserve switch default; E + reserve count interpretation; carry API for interrupting a job; whether E appears as a pinned actual-inventory row; exact weapon stat weights.

## Batch status audit — 2026-12-01

- D1-D5 and the old `UiDragSession` contract are historical. The current drag contract is `UiDragState` + `UiDragTarget` + `UiDragResult`/`TryComplete` + `UiDragAxis`; see `docs/explanation/equipment-drag-model.md`.
- B0 inventory read model: implemented (`InventoryPlanEntry`, `InventoryEntries`); keep B0 verification/documentation as prerequisite, do not recreate.
- B1.1-B1.3: file split/action helper/dead-code pass mostly implemented; verify rather than repeat.
- B1.5 Required inventory order: implemented.
- B1.6 set editor inventory order and drag parity: implemented.
- B1.7 drag unification: implemented; old D tasks must not be restarted.
- B1.8 UI density/if cleanup: paused.
- B1.9 Detail tab parent-drag parity: paused.
- B1.10 naming normalization: paused; UI Default label exists, code rename not done.
- B2: active. Original "set groups" wording is superseded by the confirmed functions/tags model below. Next slices are read model, stock source unification, E/C projection, per-tag reserve switch and force fallback.
- B3: the Equip now/radius gadget exists; emergency gizmo and the remaining thin action facade are pending.
- B4: autonomous execution remains pending.