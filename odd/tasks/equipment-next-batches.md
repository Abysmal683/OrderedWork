# Equipment — cleanup and next feature batches

Branch: `feat/equipment-v1`
Baseline: `87d5879`; build 0/0; tests 77/77; localization 0/0.
Runner: `pwsh scripts/verify.ps1`.
Status: planning only. No code changes in this document.

## Specs

- S1: Batches B0 and B1 are **behavior-preserving**. They may move, rename,
  split, document or deduplicate code; they must not add or remove a user
  feature, change a UI state, change a persisted schema or change a localized
  string.
- S2: B0 and B1 keep the current 77-test behavior. New tests may only pin
  existing behavior; no expected value may change to make a test pass.
- S3: B0 owns inventory composition. One plan model is authoritative for the
  Required view, execution and the future gizmo/autonomous paths.
- S4: B1 owns general workspace cleanup. It must reduce duplicate state and
  file size without changing output.
- S5: Set groups (B2) start only after B0/B1 close. Group composition must use
  the B0 plan contract; it must not add a second resolver.
- S6: The gizmo (B3) is an action layer over the B0/B2 plan contract. It must not
  rebuild equipment logic.
- S7: Autonomous execution (B4) is last. It reuses the same plan and action
  facade; it must not scan the whole map per frame or bypass `Dynamic`/`Fixed`,
  draft, mental-state or forced-job rules.
- S8: Every batch updates its documentation and records verification evidence
  in this file and the relevant reference docs.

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

**Acceptance:** identical UI and execution behavior; 77 existing tests stay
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

**Acceptance:** no user-visible behavior change; tests 77+ characterization;
localization keys and UI strings unchanged; `verify.ps1` 0/0.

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
- B4.2 Reuse the B0/B2 plan and B3 action facade.
- B4.3 Respect drafted, mental state, player-forced jobs, reservations and
  `Dynamic`/`Fixed`.
- B4.4 Add settings, debug evidence, runtime checklist and failure recovery.
- B4.5 Tests: trigger gates, cooldown, no-plan, no-stock and draft/mental-state
  exclusions.

**Acceptance:** autonomy is opt-in, bounded, observable and cannot loop.

## Log

- L1: Batch plan created after the signed-inventory fix. B0 and B1 are
  behavior-preserving; B2/B3/B4 are ordered feature batches. Baseline
  `87d5879`, build 0/0, tests 77/77, localization 0/0.
