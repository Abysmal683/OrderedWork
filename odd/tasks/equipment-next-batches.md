# Equipment next batches

Last updated: **2026-12-09**
Branch: `feat/equipment-drag-reset`
Status: **B2-B5, B7, B8 and B10 complete**; B6.2.3 anchor lifecycle, wall-aware area and overlap alert complete; pre-work loop/backoff, outfit-stand store and cleanup revalidation applied (L318); post-work and PUAH cleanup pending.

## B6 approved design (2026-12-07)

This section supersedes the older B6.B/B6.B6 drafts below; those remain historical
analysis. B6 implementation is intentionally paused until B8 is complete.

### Anchor model

> **Revision 2026-12-07:** B6.1.1 is simplified to one local search area
> around the pawn/current search origin. The automatic path does not select a
> storage or scan storage contents. B6.2 explicit anchors are the precision
> tool: they are checked by WorkType and radius/path, not by item content.

- Anchors are per-map storage data, not per-pawn. Each anchor stores
  `mapUniqueId`; legacy anchors without it are bound once on load when exactly
  one live eligible building matches, and are dropped when missing or ambiguous.
- Anchor areas use the trade-beacon wall model: traverse passable regions from
  the search center, never enter a door region, and keep only cells inside the
  configured radius. Open rooms and outdoors still work; walls and closed doors
  stop the search. No `Room` instance is persisted.
- Method 1 (automatic): derive a work anchor from the job.
  - `newJob.targetA/targetB` building with `InteractionCell` -> that cell.
  - Fixed cell target (mine/fish/construction) -> target cell.
  - Moving target or no target -> pawn position.
  - First radius finds the nearest player storage by path cost.
  - Second radius searches clothing around that storage.
  - If no storage exists, fall back to the pawn and drop at its cell.
- Method 2 (explicit): a storage or zone can be marked as a dressing anchor.
  - Store work-type filters, radius and active state.
  - Explicit anchors beat the automatic choice.
  - If none applies or the anchor is full, fall back to the next storage and then
    the pawn/ground.
- No new building is approved for B6 v1. A gizmo on existing storage/zone is the
  preferred implementation.
- Two anchors that share a WorkType and compete in the same wall-aware area
  produce a persistent alert listing both anchors. Clicking the alert jumps to a
  culprit. The alert has a General setting to disable it; no temporary message
  is used.
- Pre-work uses the work/dressing anchor for search; explicit anchors are the
  safe-staging tool for dangerous work such as radiation. There is no custom
  danger detection: only vanilla `Drafted`, `Downed` and `InMentalState` gates.
- Range formula: `base * (1 + factor / 100)`; 0 = base radius, 100 = double.
  Search still uses reachability/path cost and never becomes a whole-map scan
  unless the player explicitly requests it.

### Storage audit (vanilla + DLC)

- `Building_Storage`: `ISlotGroupParent` and `IStoreSettingsParent`; contents are
  spawned in slot-group cells, so ground enumeration sees them. Hopper and shelf
  defs use this class.
- `Building_Bookcase` (Core): `IThingHolder`, `IStoreSettingsParent`,
  `IStorageGroupMember`; direct held contents.
- `Building_OutfitStand` (Odyssey): `IThingHolder`, `IStoreSettingsParent`,
  `IStorageGroupMember`; holds apparel and one weapon.
- `Zone_Storage` is a `Zone`, not a `Thing`. Its items are already ground items
  for method 1. Explicit zone anchoring is approved for B6.2 as the cheap option:
  use the zone identity and its `StorageSettings`, not `listerBuildings`.
- Modded storage must be audited for `IStoreSettingsParent`/`IThingHolder`.
  Start with the known vanilla/DLC classes instead of assuming every storage.

### Clothing and restore order

- Civilian clothing: inventory -> matching storage -> ground.
- Work clothing at end: storage if it accepts the item; otherwise ground under
  the pawn. No theft protection or ownership magic is added.
- `EndCurrentJob` only marks a pending restore. `EquipmentAutonomyService` runs
  it later when the pawn is in a normal state; it never starts equipment jobs
  directly from the end-job postfix.
- Restore reuses `EquipNow`/the existing planner and search origins.
- Persistence: dressing-anchor settings are keyed by Thing/Zone identity; losing
  them when the building is destroyed is accepted. Vanilla already persists the
  current job and queue; only `PendingWorkRestore` needs custom persistence.

### Storage filter helper

- The quick filter gizmo writes through vanilla `StorageSettings`/`ThingFilter`.
- It only adds per-Def allow entries by default; it never touches quality,
  durability, priority or special filters.
- Vanilla already offers disallow-all, so Ordered Work does not need to provide a
  destructive “disallow other Defs” action by default.

### Out of scope for B6 v1

- new dressing building;
- radiation or environmental danger detection;
- automatic zone-anchor scanning (method 1 uses ground items; explicit zones are B6.2);
- per-pawn anchor ownership;
- route corridor sampling beyond the two-radius automatic search.

This is the current plan. Earlier batch details and task logs are preserved in
`archive/equipment-next-batches-pre-b2.md`. The drag design that used
`UiDragSession` is preserved in
`archive/equipment-drag-system-legacy.md` and is not current.

## Current model

```text
Function = Mandatory / Emergency / Work / Default
Tag      = apparel layer (the old "set")
Forced   = player lock above every function
Vanilla  = free-cell fallback, never a function
```

Fixed priority:

```text
Forced > Mandatory > Emergency > Work > Default > Vanilla
```

Resolution order:

```text
function
→ tag order
→ tag execution order
→ local alternative priority
```

A higher layer claims cells first; lower layers fill remaining cells. Forced
cells are blocked. Blocked cells reserve their yellow cells. Blue is editor-only
and is not an equip state.

## Completed

- **B0** inventory read model and signed inventory composition.
- **B1.1-B1.3** behavior-preserving file split, shared inventory action helper and
  dead-code pass, as reflected in the code. Verify rather than repeat.
- **B1.5** Required inventory order.
- **B1.6** set editor inventory order and drag parity.
- **B1.7** drag unification: completed, then superseded by the `UiDragState`
  contract. Do not restart D1-D5.
- **DR0/DR1** current drag consolidation: `UiDragState`, `UiDragTarget`,
  `UiDragResult`/`TryComplete`, `UiDragAxis`, floating ghost and insertion
  visual. Legacy `UiDragSession` is deleted.
- **B2.1** inventory read model: `InventoryPlanEntry` carries tags, override,
  target, carried, equipped and missing; `Missing` is the shared execution/UI
  value.
- **B2.2** stock query: one source pipeline for inventory, worn, hand and ground;
  ground search respects area, policy, reservation, forbidden and path cost.
- **B2.3** execution split: planning, apparel jobs, primary jobs and inventory
  jobs live in dedicated methods; B5 will split them into separate files.
- **B2.4** force/primary/inventory behavior: player force is the fixed top
  priority; forced primary fallback is temporary; secondary primaries reserve
  only their first alternative.
- **B2.5** copy selection: the tag/alternative chooses the Def. Apparel copies
  compare armor, comfort, usable durability floor and quality. Weapon copies
  compare DPS, accuracy, penetration, range and quality. Durability is not a
  weapon replacement criterion.
- **B2.6** forbidden: forbidden is a ground-search gate; an item already held in
  inventory or worn is not blocked by the map-forbidden flag.

## Paused

- **B1.8** UI density and `if` cleanup.
- **B1.9** Detail tab parent-drag parity.
- **B1.10** naming normalization. UI `Principal` is labeled Default; code and
  save keys remain compatible until a dedicated rename.

These are separate from B2. Do not mix them into the E/C or reserve slices. B2 is closed; use this section as behavior reference, not as a TODO list.

## B2 slices (completed / reference)

### B2.1 Inventory read model

Add to `InventoryPlanEntry`:

```text
Tags
Override
Target
Carried
Equipped
HasDemand
```

Central math:

```text
demand    = tag contributions + override
available = carried inventory + matching equipped
missing   = max(0, demand - available)
```

Required, inventory and execution must read the same result.

### B2.2 Stock query

One source/filter pipeline:

```text
def index
→ spawned / wearer / forbidden
→ search area
→ ApparelPolicy
→ CanReserve
→ cheap score / protection cache
→ CanReach last
```

Inventory and worn/hand lists are small direct sources; read them before the
ground search. Rename the misleading `FindAvailableInventoryThings` to a
map-items-to-haul helper.

### B2.3 Split `BuildDressJobs`

Behavior-preserving split:

```text
BuildPlan
BuildApparelJobs
BuildPrimaryJobs
BuildInventoryJobs
```

Do not change action order in the split commit.

### B2.4 E/C, reserve switch and force

- `E` is an equipped-primary projection. It uses the primary menu, never the
  inventory menu.
- `E` has no Dynamic/Fixed button when it is only a ghost. When a tag/override
  demands that Def, show the normal inventory row and count E as available.
- The first increment from a ghost establishes override 1, not 2.
- `C` is a carried item in the carry tracker, not an inventory reserve. Living
  carry exposes only Drop and Info; non-living carry may expose Drop, Store,
  Use and Info.
- Per-tag switch: `Reserve primary when a higher primary exists`. When on and a
  higher primary wins, the tag contributes one target for its primary/first
  entry only. Secondary alternatives never become reserves.
- Force primary is stored on the pawn by DefName. It protects the matching
  current weapon. If no copy exists, the tag may fill the hand temporarily
  (force fallback B); the force remains pending.

### B2.5 Copy selection

The tag/alternative list chooses the Def; stats compare only copies of that same
Def.

```text
apparel: armor → comfort → usable-durability floor → quality → path distance
weapon:  DPS → accuracy → penetration → range → quality
melee:   DPS → quality
```

Quality and material feed `GetStatValue`; they are not a separate gate that can
hide a better material. For apparel, durability matters only while the piece is
still usable; inventory reserves additionally prefer the most durable copy.
Inventory apparel/weapons ignore the map-forbidden flag and use path cost for
ground candidates.

### B2.6 Forbidden

Forbidden is a hard gate for automatic ground searches. An item already held in
inventory or worn is not blocked by the map-forbidden flag. A forbidden
worn/hand item is player-owned; automatic equipping must not remove it. Only an
explicit player action may move it.

## B5 refactor plan (completed / reference)

Reason: `EquipmentExecutionService` is 1109 lines and mixes stock selection,
comparison, job creation, ordering, cancellation, transfer and diagnostics.
Further behavior changes should follow this split instead of adding another
branch to the same method.

Behavior preservation is mandatory. Each slice gets characterization tests and
one work-unit commit before the next slice.

### Target responsibilities

```text
EquipmentPlanService        plan + catalog cache composition
EquipmentCandidateSelector  inventory/worn/ground candidate choice
ApparelComparer             armor, comfort, durability floor, quality
WeaponComparer              DPS, accuracy, penetration, range, quality
InventoryComparer           target copy choice, reserve durability
EquipmentJobPlanner         plan -> job intents, no RimWorld Job creation
EquipmentJobFactory         intent -> concrete Job
EquipmentJobScheduler       cancel queue-first, stop current, register, enqueue
EquipmentJobOrderer         inventory first, nearest ground route, path cost
EquipmentTransferService    safe store/drop/re-equip fallbacks
EquipmentDiagnostics        probes and logs behind one flag
```

### Slices

1. **B5.1 Characterization**: lock the cases already found: same-Def quality,
   different-Def list order, force, worn fallback, inventory full, caravan,
   remove-all with an active job, inventory wear stationary, wall path.
2. **B5.2 Comparers**: extract apparel/weapon/inventory comparison as pure
   functions. No job or UI changes. `EquipmentComparers.cs` now owns the
   purpose-aware apparel and weapon comparisons; `EquipmentStockService` keeps
   thin wrappers while the remaining stock search is split.
3. **B5.3 Candidate selector**: `EquipmentCandidateSelector` owns best
   inventory/ground choice; `PathCostCache` is passed through apparel search,
   inventory search and the ground route. Primary source uses the same cache
   overload, including primary upgrades and fallback jobs.
4. **B5.4 Job planner/factory**: `EquipmentJobFactory` creates jobs;
   `EquipmentJobPlanner` orchestrates; apparel, primary, inventory and ordering
   are separate planners. `EquipmentApparelPlanner` owns apparel policy and
   vanilla fallback.
5. **B5.5 Scheduler**: `EquipmentJobScheduler` owns `StopCurrentWork`, `Queue`
   and the public cancellation facade. `EquipmentDressTracker` remains the
   state store; its internal helpers can be collapsed later without changing
   callers.
6. **B5.6 Thin JobDrivers**: `EquipmentTransferService` owns safe weapon/apparel
   handoff; `WearFromInventory` and `EquipFromInventory` now call it instead of
   mutating inventory directly.
7. **B5.7 UI actions**: `EquipmentActionAvailability` owns cheap assigned-set
   and worn-apparel checks; the gizmo no longer carries its own duplicate
   availability logic.
8. **B5.8 Optimization**: path cache is shared through apparel/inventory/primary
   and route ordering; equipment probes now use `EquipmentDiagnostics`, gated by
   the existing `Equipment` log category. No per-frame catalog, plan, disk or
   map scan.

### Acceptance

```text
EquipNow orchestration under ~150 lines
no job driver mutates inventory without transfer fallback
one cancellation implementation
one candidate-source implementation
comparers unit-tested without RimWorld Pawn objects where possible
```

### B5 audit (2026-12-02)

```text
DLL source == installed
Core source == installed
Language files source == installed
Build 0/0
Tests 89/89
Localization 0/0
```

Removed unused B5 helpers: `CompareApparel` wrapper, `ApparelUsable`,
`FindBestApparel`, `HasWornApparel`.

Remaining boundary: `EquipmentExecutionService` is still the public action
facade (equip/drop/take/inventory actions) at ~524 lines, but job planning is no
longer inside it. `B5.8` stat snapshots remain a micro-optimization, not a
correctness requirement.

### B5 baseline and destination

Started after B2 closed at commit `95a2926`:

```text
EquipmentExecutionService  1109 lines
EquipmentStockService       479 lines
no EquipmentJobPlanner
no EquipmentJobFactory
no EquipmentCandidateSelector
```

Current state after B5.2-B5.4 slices:

```text
EquipmentExecutionService   ~524 lines
EquipmentJobPlanner          ~71 lines
EquipmentApparelPlanner     ~231 lines
EquipmentPrimaryPlanner     ~154 lines
EquipmentInventoryPlanner    ~48 lines
EquipmentJobOrderer         ~104 lines
EquipmentStockService       ~300 lines
EquipmentComparers          separate
EquipmentCandidateSelector  separate
EquipmentJobFactory         separate
PathCostCache               separate
```

Destination is the B5.8 acceptance:

```text
EquipNow orchestration under ~150 lines
one candidate-source implementation
one cancellation implementation
job drivers use transfer fallbacks
comparers testable outside RimWorld
no per-frame plan/catalog/path scan
```

The remaining B5 slices are the shared apparel policy/helpers, scheduler,
JobDriver thinning, UI action availability and path/stat diagnostics.
### Lock semantics (approved)

```text
Apparel forced lock
→ automatic planning never replaces it
→ manual equipment action is the explicit escape hatch

Primary forced lock
→ if the locked Def is already in hand, keep it and do not upgrade copies
→ if it is not in hand, search the best-quality available copy of that Def
→ if none is available, temporarily fall back to tag primaries without
   clearing the force
```

This keeps a player-locked primary fixed while still allowing the pawn to use
the intended tag loadout when the locked weapon is physically unavailable.
## B4 scope (basic autonomy)

B4 is deliberately small:

```text
idle auto-dress
short cooldown/hysteresis
search range reuse
draft / mental / forced gates
no per-frame map scan
```

No stands, tables, outfit anchors or autonomous cross-map relocation in B4.
Those belong to B6 only after a real interaction model is designed.
### B4 implementation order

Reference studied: `PACompactReload` / Compact Ammunition UI backup. Useful
patterns only: interval ticks instead of per-frame scans, pending-job dedupe,
inventory-before-map search, manual-first/job-queue split, and silent success /
explicit failure messaging. Do not copy its Harmony scope or map-wide scan.

1. **B4.1 Contract and gates**: idle, spawned, colonist, undrafted, no mental
   break, no active equipment job, no pending equipment job, assigned set
   exists, map exists. Implemented.
2. **B4.2 Trigger**: `Pawn.Tick` postfix on a fixed 180-tick hash interval,
   never per frame. Implemented.
3. **B4.3 Plan reuse**: normal autonomy uses **whole map**; the future
   Work-triggered path must limit range so it does not fetch gear far from the
   final work target. The existing planner is reused.
4. **B4.4 Autonomous queue**: enqueue jobs last; never interrupt current work,
   never call `StopCurrentWork`, never clear unrelated jobs. Implemented.
5. **B4.5 Hysteresis**: per-pawn cooldown state; a player-forced job resets a
   600-tick autonomy timer so the force can finish before another dress attempt.
   Repeated failure backoff remains pending.
6. **B4.6 Tests/diagnostics**: idle success, working pawn not interrupted,
   draft/mental/forced skips, pending dedupe, range disabled, no assignment,
   lock respected, no per-frame allocation/scan. In progress.

B4 stops before stands, tables, anchors, cross-map relocation, and emergency
combat behavior.
### B4.3 WorkType vs B6 stands

These are deliberately separate.

```text
B4.3 WorkType autonomy
→ decides WHEN a work-triggered dress runs
→ uses the active WorkType set
→ limits search to the configured radius
→ logs trigger=work-type, radius, wholeMap=false
→ does not own storage or restore after the job

B6 stands/tables
→ physical anchor and storage
→ saves civilian clothing
→ equips work clothing
→ restores civilian clothing after the job
→ stores/drops work clothing in the stand or table zone
```

B6 is the transaction layer. B4.3 must not grow apparel stashing logic; that
would leave a half-built bridge between the two. Pre-work now runs for every
WorkType job, not a hard-coded allowlist; `ChopTree`, hauling and emergency work
jobs are included. It still uses the config radius for now; B6 will own
rule-based per-worktype range. Pre-work logs `begin` and `skip` with work, job
and forced flags.
### Interruption safety

Autonomy and pre-work must never interrupt an in-progress job:

```text
pre-work: runs in StartJob prefix before the new job begins
autonomy: EnqueueLast only
manual: StartJob / StopCurrentWork may interrupt by explicit player action
B6 restore: waits for the work job to end; no mid-job restore
```

Treat these as loss-sensitive if manually interrupted:

```text
TendPatient / FeedPatient
surgery or medical operations
taming / training steps
Haul / Refuel / TakeInventory / deliver jobs (carried state)
```

Progress stored on the target/building is generally resumable:

```text
Mine, Construct, Deconstruct, Repair, Smooth
DoBill, Cook, Butcher, Craft, Art
Harvest / PlantCut
```

This distinction is informational for manual actions; no automatic path may
interrupt these jobs just to change clothes.
## B6 — outfit stands/tables (design-gated)

B6 is not another idle-autonomy patch. It is the physical work-clothing
transaction.

### What it offers

```text
work table / outfit stand as a physical anchor
save civilian clothes before work
wear the WorkType set
restore civilian clothes after the job
store or drop the work clothes at the anchor
fallback when there is no table:
  player reference, stand, or unlimited search (to decide)
```

### Anchor rules to decide first

```text
what object is an anchor?
  vanilla work table
  modded outfit stand
  a player-designated cell/zone
  a combination

how far can the pawn search from the anchor?
what happens if the anchor is occupied?
what happens if the anchor is full?
what happens if no anchor is assigned?
does draft/mental/cancel use the same restore path?
```

### Transaction slices

1. **B6.1 Contract**: anchor types, fallback, capacity, range and cancel rules.
2. **B6.2 Snapshot**: remember civilian apparel before swapping.
3. **B6.3 Store**: inventory first, then anchor, then safe ground drop.
4. **B6.4 Wear**: reuse planner/job factory; no duplicate drift logic.
5. **B6.5 Restore**: after the work job ends; restore civilian outfit and
   store/drop work clothes. Never restore mid-job.
6. **B6.6 Anchor UI**: select/clear anchor, show capacity and missing item
   reasons.
7. **B6.7 Safety tests**: full inventory, caravan/no map, forced/locked pieces,
   mental break, cancellation, anchor occupied/full, no anchor.

No B6 code starts until B6.1 is agreed. This keeps stands and tables out of the
already-stable autonomy path.
### B6 detailed contract (B6.B)

The working name is **work-dress ritual**, but the unit of state is a
**worktype session**, not a single job.

```text
WorkSession
  pawn
  workType
  anchor
  civilian apparel snapshot
  work apparel snapshot
  pending restore/cleanup
```

### Anchors

Priority is destination-aware and scoped to the exact job:

```text
1. the work table targeted by this pawn/current job only
2. the bed targeted by this pawn/current job only
3. mannequin / outfit stand
4. building/container with storage capacity
5. stockpile zone
6. no anchor -> whole-map search for dress sources
```

Do not score unrelated work tables or beds. A work table or bed outranks a
mannequin because it is already the final destination of the work. A mannequin
at the far edge of the target is a time cost, not an automatic win.

For mannequin/container/zone candidates, score by **walking route**, not
Euclidean distance:

```text
route cost = pawn -> anchor -> work target
or, when the target is unknown, pawn -> anchor
```

Use the existing `PathCostCache`. Keep the work-table/bed destination anchor
fixed; only movable storage anchors compete by route cost. Apply a margin so a
tiny improvement does not cause churn:

```text
only replace the current anchor when the route improvement exceeds a small
margin. Default 5%; add a mod setting from 5% to 100% for players who want
separate mannequin/worktable choices to persist.
```

All anchor searches still respect the configured radius around the chosen
anchor, except the explicit no-anchor fallback (whole map).

### Civilian clothes

```text
1. try pawn inventory
2. if full, drop unlocked near the anchor
3. never delete or forbid-lock the pawn's personal piece
```

### Work clothes at the end

Restore civilian apparel when the worktype session ends:

```text
same worktype continues -> keep work clothes
different worktype / idle / needs break -> restore
```

A work piece is kept when it still belongs to:

```text
mandatory
emergency
default
next WorkType (if already known)
forced
```

Otherwise remove it and return it to its **origin**:

```text
1. the same anchor/container/zone it came from
2. the nearest origin-side storage with capacity
3. the nearest walkable point to the origin
4. only then a safe drop near the station
```

Personal clothes follow the same rule: inventory first, then the origin
storage, then unlocked ground near the origin. Never leave clothes in the
middle of nowhere just because the pawn passed there.

### Ritual rules

The ritual is automatic, not a manual button in the first implementation.

```text
not after every job
only when the worktype session ends or the next activity makes a swap useful
skip if the next job is the same worktype
defer/skip for very short needs breaks where swapping costs more than keeping
```

A manual “dress and work” action can be evaluated later, but is not part of
B6.B's first acceptance.

### Tool assessment

```text
Custom JobDriver/JobDef       yes, required for clean store/restore jobs
EquipmentTransferService      reusable for safe item movement
Existing planner/factory      reusable for the apparel selection
StartJob/EndCurrentJob hooks  needed to detect worktype session boundaries
Vanilla work drivers          do not patch
Anchor/storage discovery      new service; no vanilla patch required
Next-job prediction           best-effort from current queue; ritual must be safe
                              when prediction is unavailable
```

So the answer is: current tools cover selection, transfer and job creation, but
B6 needs a session tracker plus at least one custom job path. Patching vanilla
work drivers is not the plan.

#### B6.B weapons and required inventory

The current job layer covers only part of this:

```text
EquipFromInventory
→ stores the current primary in inventory first
→ then equips the inventory weapon

Equip from ground
→ vanilla Equip can drop the old primary on the ground
→ B6 needs a StorePrimary pre-step or a custom EquipFromGround driver
```

Required inventory such as medicine must be checked before the work job:

```text
WorkType set Inventory entry
→ InventoryPlanEntry.Target
→ AddInventoryJobs before the work job
→ source: inventory first, then map
```

`InventoryRetentionMode.Fixed` trims surplus; `Dynamic` keeps surplus. B6 must
show whether a required item is:

```text
missing -> fetch
present -> proceed
excess + Fixed -> trim
excess + Dynamic -> keep
```

Diagnostics need to log inventory targets, carried/equipped counts and missing
counts on the pre-work path.

### B6.B mod compatibility

`EquipmentPreWorkPatch` already runs at `HarmonyPriority.Last` and
`EquipmentPreWorkService` treats `fromQueue` work jobs as a loop guard. That
avoids recursion, but it also means a work job queued by another mod does not
get pre-work.

Do not patch vanilla work drivers. The safe path is:

```text
keep StartJob prefix last
do not touch other mods' jobs
mark work jobs we already pre-worked instead of skipping every fromQueue job
skip only our own dress/equip jobs and jobs already marked
```

Common Sense / PUAH can insert haul/deliver jobs before a worktype. Those jobs
must remain theirs; our pre-work should only react to the final WorkType job,
not replace their utility jobs.

### Remaining B6 questions

```text
1. Origin of return: worktable/bed position first, otherwise the anchor or
   session-start position. (Current recommendation.)
2. Route margin for mannequin/storage selection: 5% or a few cells, then
   prefer the destination-bearing table/bed.
3. If a work table exists but is full/unreachable, fall back to the next
   storage or to inventory?
4. For a very short next activity, skip the restore and keep work clothes until
   the next WorkType. Use a low cooldown so eating/rest/needs do not trigger a
   costume change.
```
### B6 inventory cap and end-of-work cleanup

The current `Dynamic` default can let a pawn fill the entire inventory with a
single requested material. Proposed rule:

```text
all set and override inventory targets -> Fixed
Dynamic is removed from the execution model
Fixed keeps target, releases surplus
required item is still filled to target first
```

This prevents medicine/steel from becoming an accidental permanent stockpile.
`TrimFixedInventory` must run both before work and at work-session end; never
delete below the target.

At work-session end, the ritual also releases work-only inventory:

```text
inventory entries sourced only from the ending WorkType
tools that belong only to the ending WorkType
carried resources explicitly acquired for that WorkType
```

Items still selected by mandatory/emergency/default/next WorkType/forced are
kept. Release order is the same as clothing: origin anchor -> origin-side
storage -> unlocked ground near origin.

### Outfit Stands Plus reference (source verified)

The workshop mod `3545172389` was inspected directly.

Its return-to-stand job is one job targeted at the stand:

```text
Notify_Starting:
  collect worn apparel accepted by stand settings
  ignore apparel locked by pawn apparel rules
  collect stand apparel that cannot be worn together with the pawn's set
  duration = sum of EquipDelay * 60
  mechanized stand applies an equip-speed factor

MakeNewToils:
  Goto interaction cell
  progress delay
  DoTransfer:
    remove accepted worn apparel
    RemoveApparel from stand and Wear civilian
    AddApparel transferred apparel to stand
    transfer weapon if stand accepts it
```

This confirms the one-job stand swap is the right model and avoids a separate
haul job. The mod respects `StoreSettings.AllowedToAccept`,
`ApparelUtility.CanWearTogether`, `pawn.apparel.IsLocked`, and its own
`AllowAddingItems` switch.

Manual `AddApparel` can accept before the normal storage system later moves the
item; autonomous B6 should validate first instead of copying that shortcut.

### PUAH API finding

Pick Up and Haul is patch-driven. Its assembly exposes internal job/giver
classes and is not a stable public inventory API. Strings/types inspected
include `HaulToInventoryJob`, `TryMakeUnloadJob`, `JobDriver_UnloadYourHauledInventory`,
`StoreInInventory`, `FindStoreLocal`, `IsForbidden`, `CanReserve`, reservation
helpers and `cachedHasForcedJob`.

Conclusion:

```text
do not call PUAH internals
do not add a hard dependency
produce normal spawned/inventory/storage items
respect vanilla forbidden/reservation/storage rules
let PUAH consume them as normal haulables
```

If our transfer leaves a real spawned item in a valid storage cell, PUAH can
pick it up normally. If it is stored in inventory or an anchor, it is already
where it belongs.

The “temporary clothing basket” is dropped as a concept: the anchor itself is
the basket. No new building/container is needed.
### Temporary inventory policy

Do not let work clothing accumulate indefinitely in the pawn inventory:

```text
session end:
  if work piece belongs to required tags/next WorkType/forced -> keep
  otherwise transfer to anchor/stand
  if anchor rejects/full -> unlock-drop near the work origin

fixed inventory target:
  keep exact minimum
  release surplus at session end
```

The pawn must not keep an unneeded work outfit merely because PUAH could later
move it. PUAH handles distribution after items are dropped/stored; B6 should
not leave the inventory silently saturated.
### Temporary clothing basket — keep it as an anchor fallback

Do not add a new clothing-basket entity in the first implementation.

```text
civilian clothes
→ inventory first (no walking)
→ anchor/origin storage if inventory is full
→ unlocked drop near the origin

work clothes at session end
→ keep if mandatory/emergency/default/next WorkType/forced
→ otherwise inventory
→ anchor/origin storage
→ unlocked drop near the origin
```

A “clothing basket” is just a player-designated stockpile/outfit stand and it can
reuse the same anchor rules. A custom `Building_EquipmentBasket` is only
justified if the stockpile/stand fallback proves insufficient.

The priority is time:

```text
inventory first
do not force a walk to storage just to save an item
drop near the origin when storage is far/full
restore using the existing Wear job
```

No extra entity, haul loop or basket UI until the simple path is measured.
### B6 outfit stand findings (RimWorld Odyssey)

Verified API on `Building_OutfitStand`:

```text
innerContainer / settings / HeldItems
AddApparel(Apparel)
RemoveApparel(Apparel)
TryAddHeldWeapon / RemoveHeldWeapon
CanEverStoreThing / HasRoomForApparelOfDef
GetFloatMenuOptionToWear / GetFloatMenuOptionForForceWear
GetGizmos
allowRemovingItems
IApparelSource.ApparelSourceEnabled
SetAllowHauling(bool)
HaulToContainerDuration(Thing)
```

Useful conclusions:

```text
outfit stand can accept apparel directly (fast path)
its gizmo switch controls whether autonomous use may take from it
manual outfit wear can force/lock the items it just placed
manual AddApparel appears to accept before later storage validation
```

Do not assume the manual behavior is safe for autonomous transfer. Automatic
B6 should validate `settings.AllowedToAccept`/`CanEverStoreThing` and capacity;
manual player actions may intentionally bypass that and let the stand's normal
hauler fix placement later.

### Revised B6 order

```text
B6.C1 Anchor model and search
  exact worktable/bed
  outfit stand / shelf / stockpile
  player reference / no-anchor fallback
  range and path scoring

B6.C2 Deposit equipment into the anchor
  outfit stand AddApparel
  shelf/container ThingOwner.TryAdd
  stockpile Accepts + place
  inventory -> anchor -> unlocked ground

B6.C3 Pickup / drop / restore decisions
  respect ApparelSourceEnabled / allowRemovingItems
  respect storage settings and capacity
  do not take locked/forced pieces
  restore civilian when the WorkType session ends
```

This order keeps “where does it go?” before “how do I choose what to pick up?”.
### B6.B6 anchor storage (research)

Vanilla storage surfaces verified from the API:

```text
Building_OutfitStand
  StorageSettings
  HeldItems
  AddApparel(Apparel)
  RemoveApparel(Apparel)
  Accepts / CanEverStoreThing
  -> direct fast path for apparel

Building_Storage (shelves, normal storage)
  GetStoreSettings()
  Accepts(Thing)
  IThingHolder / ThingOwner
  -> owner add, otherwise place at cell

Zone_Stockpile
  StorageSettings
  Accepts(Thing)
  Cells
  -> place at a valid cell

Building_Bookcase
  only books by definition
  -> not an apparel target unless a mod changes acceptance
```

Storage rules to honor:

```text
StorageSettings.AllowedToAccept(thing)
StorageSettings.Priority
ThingOwner.CanAcceptAnyOf
Zone_Stockpile.Accepts
path cost to the storage
```

Proposed simple behavior:

```text
1. inventory
2. nearest/highest-priority valid anchor storage
3. direct add to outfit stand/shelf/stockpile
4. unlocked drop next to the anchor
5. never delete the item
```

The initial B6.B6 does **not** force the pawn to walk to storage before
dressing. The current Wear job can remove/replace in place; removed clothing is
routed to the selected storage. Walking to a stand first is a later optimization
if it proves worth the extra travel time.

Outfit stands are the preferred fast path because `AddApparel` stores directly.
Modded shelves/containers are supported when they expose `StorageSettings`,
`Accepts`/`AllowedToAccept` and a valid `ThingOwner` or stockpile cell.
### B6 primary weapon policy

```text
new primary from inventory
-> store old primary in inventory first

new primary from ground
-> add StorePrimary pre-step or custom EquipFromGround
-> old primary inventory first
-> if inventory full: unlocked ground at the origin/worktable area
-> required/forced pieces are never deleted
```

Do not drop a usable old weapon because the new weapon came from the ground.
A required/forced weapon is never sacrificed to make room silently.

### Mod compatibility

Common Sense (`avilmask.CommonSense`) and Pick Up and Haul
(`Mehni.PickUpAndHaul`) are installed. No need to enable them to design/read
their APIs, but final acceptance should run once with both enabled in a test
save.

Compatibility stance:

```text
do not patch their work drivers
keep EquipmentPreWorkPatch at HarmonyPriority.Last
ignore their utility haul/deliver jobs
mark our own pre-worked jobs so fromQueue can be allowed for other mods
never remove/overwrite their queued work
```
## B6.B implementation slices

1. `B6.B1` Session contract and anchor resolver.
2. `B6.B2` Snapshot civilian apparel at worktype start.
3. `B6.B3` Store civilian clothes: inventory -> anchor -> unlocked ground.
4. `B6.B4` Wear WorkType set through existing planner.
5. `B6.B5` Detect worktype end and restore.
6. `B6.B6` Multi-anchor storage and capacity fallback.
7. `B6.B7` Ritual/prediction rules and quick-need hysteresis.
8. `B6.B8` UI: anchor assignment, capacity and blocked reasons.
9. `B6.B9` Safety tests: full inventory, caravan, forced, mental, cancel,
   occupied/full anchor, no anchor, multiple anchors.

No code starts before B6.B1 decisions are accepted.
## B6 rollback decision

B6.B2/B3/B5 (civilian snapshot, store, restore) are rolled back as
overengineering. The stable B2/pre-work behavior already replaced only the
planned cells; the reported problem was inventory release, not outfit restore.

Kept from the later work:

```text
non-colonist work-tab guards
gizmo radius preview
immediate vanilla inventory drops
travel-route ordering for ground primary/inventory jobs
tracker/UI cache invalidation
direct ApparelCompare diagnostics
all-worktype pre-work rule
```

Removed from active runtime:

```text
EquipmentWorkSessionTracker
EquipmentAnchorResolver
pre-work restore/store path
anchor-aware civilian transfer
```

B6 stands/tables remain a future design-gated batch. The next implementation is
a focused inventory-release pass, not another outfit lifecycle.
### B6 minimal anchor assignment (next UI slice)

After the rollback, no B6 anchor runtime remains. The API research and design
notes remain, but these were deleted from execution:

```text
EquipmentAnchorResolver
EquipmentWorkSessionTracker
anchor-aware civilian transfer
snapshot/store/restore
```

The useful Loadout idea is worth borrowing: an equipment set/WorkType can bind
to a physical destination.

Minimal safe UI:

```text
select/right-click a worktable, outfit stand, shelf or stockpile
→ Assign storage anchor
→ choose the equipment set / WorkType
→ store anchor type + target/zone id + priority
```

Display:

```text
anchor icon on the set row
anchor name / type
capacity status
clear assignment
```

Rules:

```text
worktable/bed may be a search destination, not necessarily a storage target
outfit stand/shelf/stockpile are storage destinations
valid rules and capacity still decide whether an item can be stored
no anchor assignment means existing inventory/ground fallback
no session/restore is introduced by this UI
```

This is the way to make storage assignment usable without reviving the
overengineered B6 outfit transaction.
### B6 v1 — storage assignment gizmo (simplified)

Version 1 is a binding UI, not an outfit transaction.

```text
select a storage target
→ click the equipment-storage gizmo
→ open the saved equipment sets
→ click one set
→ apply the binding
```

There is no per-item storage editor in v1. The saved set is the assignment.
The storage still decides acceptance by its normal rules. Nothing else is
changed.


No snapshot, no restore, no session, no automatic walk.

Storage classes:

```text
outfit stand
→ offer apparel Defs and primary weapon/tool Defs
→ block unrelated item types

general storage
→ bookshelf / shelf / ground / stockpile
→ offer all set Defs
```

The assignment only chooses which set elements may be stored. It does not
override:

```text
StorageSettings.AllowedToAccept
storage priority
capacity
quality restrictions
durability rules
```

In both cases, every option in the local set list is visible; the storage class
only filters the **type** of allowed set elements.

Fallback remains:

```text
no matching storage anchor
→ inventory
→ unlocked ground near origin
```
### Storage mod compatibility audit

Installed storage mods inspected:

```text
Adaptive Storage Framework     Building_Storage / ThingOwner / IThingHolder
Reel's Expanded Storage        Building_Storage / ThingOwner / IThingHolder
Supply Shelf                   Building_Storage / ThingOwner / IThingHolder
Haul Master                    Building_Storage / ThingOwner / IThingHolder
Adaptive Primitive Storage     Building-based storage Defs
Neat Storage                   Building/Stockpile based
Gravship Storage               Building/Stockpile based
```

They expose the same vanilla storage surfaces, so one generic scan is enough:

```text
Building_OutfitStand -> HeldItems / AddApparel / RemoveApparel
Building_Storage     -> GetStoreSettings / Accepts / IThingHolder
IThingHolder         -> GetDirectlyHeldThings / ThingOwner
Zone_Stockpile       -> spawned items already found by ground search
```

Do not hardcode mod Def names. Do not change storage settings, quality,
durability or acceptance rules. The scan only finds already-stored items.

Required minimal path:

```text
FindStoredApparel
→ check outfit stand source/removal switches
→ read ThingOwner contents for shelves/containers
→ extract the chosen apparel to pawn inventory
→ reuse the existing Wear job
```

The current `FindInventoryApparel`/`FindAvailableApparel` paths do not see
container contents, which is why stored clothing is invisible regardless of the
storage mod.
### Wear/replace storage policy (v1)

Recommended simple order:

```text
replaced personal clothing
→ pawn inventory first
→ anchor/stockpile with valid acceptance
→ unlocked ground only as last resort

replaced work clothing
→ source outfit stand only when it is safe to do so:
   stand is the active source and its ApparelSourceEnabled is off/not sharing
→ otherwise inventory
→ otherwise anchor/stockpile
```

Do not put personal, high-value, forced, or borrowed clothing on a
mannequin. Do not leave anything on a stand that autonomy may withdraw from.
The current extract-to-inventory-then-wear path stays; it is simpler and
preserves the existing Wear fallback. A direct wear-from-container driver is
not worth the extra state for v1.## B7 — primary inventory and require ghosts

This is separate from B6 stands. It covers how a primary slot participates in
inventory demand and how the editor exposes it.

### Model

```text
primary owner slot
→ first eligible primary is equipped, never a secondary by default

secondary primary alternative
→ only explicit inventory entry / override, never implicit stock
```

`InventoryPlanEntry.Equipped` already counts the current primary as available:

```text
require target 1 + primary in hand  -> satisfied
require target 2 + primary in hand  -> one missing
```

That behavior must remain.

### Require ghost

A required primary row may stay visible with zero stock:

```text
tag/require primary demand exists
→ row is visible at 0 as a ghost
→ it is assignable/draggable in inventory editor
→ override 0 is preserved while a primary source exists
→ do not prune it as legacy
```

If the primary source disappears and there is no tag/require/force demand, the
ghost is removed. A ghost is not a real item and must never create a take/drop
job by itself.

### Drop protection

```text
primary equipped in hand
→ never auto-drop just because inventory target is 0

primary moved into inventory
→ drop protection ends
→ if no require/tag/force keeps it, normal release may drop/store it
```

### Editor

The inventory editor should show:

```text
primary-capable Defs / alternatives
current primary in hand
ghost require at 0
source: tag / override / force
```

Primary alternatives are not automatically converted into inventory targets.
Secondaries become inventory only when explicit.

### B7 normal inventory ghosts and carry float

The normal inventory view must show two distinct ghost rows in addition to real
stock:

```text
primary ghost
  symbol: primary/weapon
  float: primary assignment / require / override
  source: tag / override / force

carry ghost
  symbol: carry/hand
  float: carry-specific actions
  source: inventory target or held-item requirement
```

For the carry ghost, the float is deliberately separate because it handles
cases that must not be treated like a normal stack:

```text
living being cannot be inserted into inventory
item currently held in the primary hand wants to move to inventory
partial consumption / eating
items that cannot be carried at all
```

The normal inventory float must not silently offer an invalid
“take/drop into inventory” action for those cases. The carry float is where
those special cases and their explanations live.

The ghost rows remain visible at zero while their source exists; they are not
real items and never create jobs alone.
### Implementation slices

1. `B7.1` Add inventory-row provenance: primary/ghost/tag/override/force.
2. `B7.2` Preserve zero-source primary ghosts; prune only legacy orphans.
3. `B7.3` Add editor rows for primary-capable alternatives and counts.
4. `B7.4` Enforce equipped-primary drop protection; release after it enters
   inventory without demand.
5. `B7.5` Tests: primary in hand satisfies require 1, require 2 shows missing
   one, ghost remains, removal clears ghost, no ghost creates jobs.

Legacy `Dynamic` inventory mode must be removed in the same cleanup pass; all
inventory targets become Fixed.
## B8 — Work Control copy/paste (complete)

Delivered in two levels:

```text
Work Control pawn row (right-click)
→ Copy/Paste WorkTypes, givers or both
→ Paste to the clicked pawn, or to the whole current selection when it contains 2+ pawns

Pawn Work panel Clipboard button
→ Copy/Paste WorkTypes
→ Copy/Paste giver orders
→ Copy/Paste both independently
```

Rules:

- clipboard is session-only and never persisted;
- Work Control paste targets the clicked pawn unless it belongs to a 2+ pawn selection; messages name source and destination;
- WorkType paste filters incapable WorkTypes and replaces the destination order;
- giver paste applies only to compatible WorkTypes already on the target;
- giver paste validates against the target effective order, including mod/runtime givers, and works in Work Control multi-paste;
- pasted giver orders equal to the global order remove the override;
- no schedules, zones, equipment or profile data are copied.

Remaining optional decisions, not required for closure:

- merge WorkTypes with destination extras instead of replacing the order;
- paste to multiple selected pawns;
- expose giver copy/paste directly on Work Control rows;
- add UI-level clipboard tests (pure filtering is covered indirectly by build/runtime tests).
## B3 (completed / reference)

B3 is now the next functional batch. It is gizmo/action semantics only.

Approved gizmo behavior:

```text
left click       -> equip every selected pawn
right click      -> float menu
normal search    -> config radius
+50%             -> dynamic config radius × 1.5
+100%            -> dynamic config radius × 2
whole map        -> entire map
open tab         -> first selected pawn
area disabled    -> left click uses whole map, menu still shows config radii
```

No emergency gizmo is part of B3; that remains a separate decision.

Test focus:

```text
single pawn Equip now
multi-pawn selection Equip now
config radius / +50% / +100% / whole map
area disabled: left click whole map, menu normal
no assigned set -> no action
draft -> no autonomous work, manual action respected
right-click menu opens
cancel gizmo clears current + queued equipment jobs
inventory wear remains stationary
ground wear follows inventory-first + nearest path
vanilla fills only unmanaged cells
```

B4 remains deferred until B3 is stable. B5 is reference-only now; do not reopen
its slices unless a regression is proven.
## Open decisions

| Decision | Options | Recommendation |
|---|---|---|
| Reserve switch default | off / on | Player-visible; default off to avoid unexpected hauling. |
| E + reserve count | E is one available copy / E adds a target | `target = tags + overrides`; E satisfies one. Three tag reserves with E requires two carried. |
| E placement in actual inventory | pinned top / normal card | Pinned read-only row. |
| Force without copy | warn only / tag fills temporarily | B: tag fills; force remains pending. |
| Carry interruption | queue / interrupt / refresh | Use vanilla carry/job API; explicit action may interrupt safely. |
| Weapon weights | DPS / DPS+accuracy / +AP+range | Resolved: DPS > accuracy > penetration > range > quality. |
| Hand secondary alternative | allow / never | Resolved: reserves never use secondaries. |
| E actual-view menu | primary / inventory | Primary only. |

## Roadmap after B2

- **B3** gizmo: left click, right-click float, config radius, +50%, +100%,
  whole map, first-selected tab. **Next active batch.**
- **B4** autonomy (basic): idle auto-dress, cooldown/hysteresis, range,
  draft/mental/forced job gates, no per-frame map scan. **Next active batch.**
- **B5** refactor: completed; see the audit and split above.
- **B6** stands/tables: future design-gated batch; not started and no code until
  the interaction model is specced.

## Superseded with context

- **D1-D5 / `UiDragSession`**: old shared-session drag design. Superseded by
  named `UiDragState` instances and `UiDragResult`; archived, do not implement.
- **DR0/DR1**: drag reset and API consolidation; completed as the current drag
  foundation.
- **Old B2 “Set groups”**: superseded by the confirmed functions/tags model.
  There is no new custom group entity; the fixed functions are the groups.
- **B1.7**: completed drag unification. Its old test matrix is historical; use
  `docs/explanation/equipment-drag-model.md`.

## Log

- L31: B2.1 first slice: tag status Complete/Contributing/Inactive; Default UI
  label; quality/durability stock ordering.
- L32: B2 stock/replacement pass: ApparelPolicy filters; protection before
  quality; durability-only replacement suppressed; forced apparel excluded.
- L33: assigned role binding fixed: Mandatory/Emergency/Default sets use the
  assignment role, not the saved set role.
- L34: documentation synchronized with B2 implementation.
- L35: worn overlap guard: better/equal worn apparel blocks a Wear job.
- L36: batch audit and current B2 simplification order recorded.

- L37: B2.1/B2.2: InventoryPlanEntry now exposes Tags/Override/Carried/Equipped/HasDemand/Missing; plan builder fills carried and equipped counts; stock search filters area/policy/reserve before ranking and defers CanReach until candidate walk. Build 0/0, tests 83/83, localization 0/0, installed 967AA1B3.

- L38: B2.3 behavior-preserving split: BuildDressJobs now delegates to BuildApparelJobs, BuildPrimaryJobs and AddInventoryJobs, then OrderJobs. Build 0/0, tests 83/83, localization 0/0, installed F6116EA1.

## Drag validation debt

The editor **Grouped** view is already part of the current drag implementation, not a future batch:

- `addedLocalGroupHeaderDrag` reorders group headers.
- `addedLocalGroupDrag` reorders alternatives inside one cell.
- Keys are `cell::def`; logs are `[RowDrag:group]` and `[RowDrag:group-header]`.
- Header/row insertion uses the shared line and floating ghost.

This is not the old B2 "set groups" feature and not a new function/tag feature. If it still has a visual or commit mismatch, treat it as a regression in the current drag adapter, not as a skipped batch.

Validation matrix:

```text
header above/below another header
row above/below inside the same cell
row at first/last position
drag a row over another cell's group
click a header without moving
click a row without moving
```

Do this before B2.4 UI work, because E/C will add more Special rows to the same inventory views.

- L39: Assignment order bug: cloned sets now use their position in the pawn role list as resolver Order instead of the saved set editor order. Reordering assigned tags now changes function/tag priority as shown in the UI. Build 0/0, tests 83/83, localization 0/0, installed 63EFD3B7.

## Future visual — quality color

Add a player-configurable quality color for apparel, weapon and equipment cells/cards. Do not implement until E/C and the stock model are stable.

Options:

```text
border only
inner tint only
border + neutral interior
```

Recommended default: border only, because it preserves the green/yellow/gray cell-state colors. Expose the quality palette in mod settings; include a reset and a colorblind-safe default set. Quality color describes the selected/equipped item's quality; it must not replace cell state colors or be the only signal (keep the quality label/tooltip).

- L40: Shared tag attribution implemented: a selected piece matching a tag's own cell alternative counts as shared coverage; OwnerCells/SharedCells expose the split. Latest DLL CA891ABF.

- L41: Grouped drag stabilization: header/row Hover skips the source row and uses a center dead zone for before/after, preventing target/line flicker while the pointer stays in the middle. Build 0/0, tests 84/84, localization 0/0, installed 6457AB3A.

- L42: Grouped drag coordinate fix: hit tests and before/after now use GUI.matrix-inverse local mouse coordinates instead of raw Event mouse position, addressing nested-scroll tremble. Build 0/0, tests 84/84, localization 0/0, installed BCFF2A21.

- L43: Assigned tag rows migrated from immediate dragEquipmentSetId reorder to UiDragState assigned-set: idle/pending/dragging, line, floating ghost, blockDrag and MouseUp commit with before/after. Build 0/0, tests 84/84, localization 0/0, installed DC3B7312.

- L44: Assigned-set floating ghost now uses the first available set apparel icon plus the set name; full held-card mirror remains a future visual slice. Build 0/0, tests 84/84, localization 0/0; install blocked while RimWorld was running.

- L45: Tag status now compares actual worn apparel: Complete/Contributing/Pending/Inactive, with Pending (blue) when a planned matching piece is not yet worn. Assigned-set drag also shows the first set apparel icon + name. Build 0/0, tests 85/85, localization 0/0, installed F87BA3CA.

- L46: Fixed pawn tag status to consume build.TagStates (the actual worn-aware states) instead of recomputing a plan-only view in EquipmentEffectivePlan; assigned-set drag now suppresses tooltips while Active, matching editor surfaces. Build 0/0, tests 85/85, localization 0/0, installed EFBF27D5.

## Post-B2.4 quality gate

Do not start a broad refactor before E/C, reserve and force are stable. Re-inspect after those slices and split only if the surface has stopped moving.

Candidate cleanup:

- Make `EquipmentTagAnalysis` distinguish planned-only from actual-worn input explicitly instead of using `worn == null` as a mode switch.
- Extract `BuildWornMap`, inventory availability and tag-state assembly from `EquipmentPlanBuilder`.
- Unify and rename the stock-query helpers; `FindAvailableInventoryThings` is a map-to-inventory helper, not pawn inventory.
- Remove the unused mouse parameters from `UiDragState.Begin/Hover` when all callers are touched.
- Keep `assignedSetDrag`, Grouped header/row and Required drag as separate named states; do not introduce another manager.

- L47: Equip now now uses active-set priority before the worn-stat guard: reordered Mandatory tags can displace an older worn tag, while lower-priority candidates still cannot displace higher-priority worn gear. Assignment add/remove/reorder bumps orderVersion so the pawn plan cache refreshes. Languages copied to the installed mod. Build 0/0, tests 85/85, localization 0/0, installed 0BBAF1EE.

- L48: Fixed false Pending from foreign plan selections; added Paused for Emergency tags outside draft. Equip-now priority guard and orderVersion refresh included. Build 0/0, tests 87/87, localization 0/0, installed 8F1B5B7B.

- L49: Inactive WorkType rows now show Paused instead of a false blue Pending; Emergency already pauses outside draft. Foreign plan selections no longer create Pending. Build 0/0, tests 87/87, localization 0/0; install blocked while RimWorld was running.

- L50: Paused is now the fallback for an inactive Emergency tag even when no plan selection exists, so blue means Pending only while drafted and Paused while not drafted. Work inactive already uses the same Paused state. Build 0/0, tests 87/87, localization 0/0; install blocked while RimWorld was running.

- L51: Paused now requires a tag with at least one desired piece; an empty tag remains Inactive. Emergency outside draft with content is Paused; active/draft Emergency without a plan is Inactive. Build 0/0, tests 87/87, localization 0/0; install blocked while RimWorld was running.

## Dual status lamps (B2.5)

The current tag status only covers apparel cells. Primary/inventory are not part
of `EquipmentTagAnalysis` yet, and the per-tag reserve switch has not been
implemented.

Plan the two indicators after B2.4:

```text
Lamp 1 = apparel cells
Lamp 2 = primary + inventory
```

Aggregate rules proposed:

```text
both Inactive                  → Inactive
any Pending/Paused             → blue aggregate (tooltip names which lamp)
both Complete                  → Complete / green
Complete + Inactive            → Contributing / yellow
Complete + Contributing        → Contributing / yellow
Complete + Paused/Pending      → blue
Contributing + Inactive        → Contributing / yellow
```

The two small squares live in the assigned tag row. The main row color is the
aggregate; the tooltip names both lamps, their states, and why. This is a visual
slice and must not invent a second resolver.

Editor switch belongs to B2.4: `Reserve primary when a higher primary exists`.

## Pending preview complement (visual, after B2.4)

Add a compact preview to each assigned tag row:

```text
[first pending apparel icon]  +N
```

`N` is the number of pending apparel pieces, not cells or body parts. Use the
tag hierarchy to choose the first pending piece. Tooltip lists up to five
pending apparel pieces; if more, append `N more`.

This belongs to the visual slice after E/C, inventory source and primary
available. It must consume the same tag read model as the status lamps; do not
recompute pending pieces in the UI.

### Status truth notes

- `Pending` requires an active function (Emergency drafted, WorkType active)
  and a tag with pieces. If hierarchy blocks the cells, it still needs an
  explicit resolution rule; do not silently call it `Inactive`.
- `Paused` requires an inactive function (Emergency undrafted, WorkType not
  current) and a tag with pieces.
- `Inactive` remains for an empty tag, or a function with no plan and no worn
  piece where the function is not a paused special case.
- A foreign plan selection never creates Pending; only matching tag
  alternatives do.

## Status lamps and action buttons — confirmed decisions

Aggregate lamp rules:

```text
Complete + Inactive        → Contributing / yellow
Paused + Pending           → Paused / blue (Paused wins)
any Paused                 → Paused / blue
any Pending (no Paused)    → Pending / blue
both Complete              → Complete / green
else contributing state    → Contributing / yellow
```

Lamp presentation:

```text
same status colors as the main tag
white/contrast border so they read against the background
two small squares: apparel, primary+inventory
```

The reserve switch is stored on the tag, not on the pawn. Primary and inventory
share the hand+inventory read logic.

Additional action surface (after B2.4):

- Inventory panel: a button to fill only its required inventory target.
- Weapons/primary panel: a button to fetch only the primary weapon.
- Drop-all control becomes a small combobox/menu with at least:
  `Drop all` and `Collect required`.
- These actions reuse the same candidate/search model; they do not create a
  second resolver.

- L52: Pending/Paused now require at least one unblocked desired cell. Emergency in draft with Mandatory already occupying its cells is Inactive, not a false Paused; inactive Work tags use the same blocked-cell check. Build 0/0, tests 88/88, localization 0/0, installed 02900A00.

## Pre-B2.4 simplification pass

Do this before adding inventory/primary status and the dual lamps. It is a
behavior-preserving consolidation, not a new feature.

1. **Shared priority helper.** Move `SourceRank`/`RoleRank` and set-order comparison out of `EquipmentTagAnalysis` and `EquipmentExecutionService` into one `EquipmentPriority` helper. Blocked-cell detection and worn-replacement both consume it.
2. **Split tag state dimensions.** Stop encoding function state and coverage in one enum. Keep the UI aggregate status for now, but expose:
   `FunctionActive`, `BlockedCells`, `ApparelCoverage`, `PendingCells`.
   `Paused`/`Pending` are then derived, not stored as competing states.
3. **Extract the tag row view.** Move label, status suffix, row color, tooltip and later the two lamps into a small `EquipmentTagStatusView` helper. Do not grow `DrawAssignedSetRow` further.
4. **One stock candidate query.** Unify apparel/equipment search filters and source order before adding pawn inventory. Rename the map-to-inventory helper.
5. **Keep `UiDragState` as-is.** No new drag abstraction; only remove unused parameters when the callers are touched.

Only after these should B2.4 add E/C, reserve switch, inventory source and the dual lamps.

- L53: Pre-B2.4 simplification slice 1: extracted shared EquipmentPriority for source/role ranks and selection ordering; EquipmentTagAnalysis and EquipmentExecutionService now use it. Build 0/0, tests 88/88, localization 0/0, installed A4FE5495.

- L54: Pre-B2.4 slice 2: tag state now separates FunctionActive and Coverage from the legacy Status enum; Pending/Paused are derived, and Work synthetic paused states carry the same dimensions. Build 0/0, tests 88/88, localization 0/0.

- L55: Pattern review recorded: Parameter Object already in UiDragTarget/UiDragResult; keep UiDragState lightweight; use FunctionActive+Coverage as the tagged status box; no State/Strategy class hierarchy yet.

- L56: Pre-B2.4 slice 3: extracted EquipmentTagStatusView for label/row-color mapping; confirmed FunctionActive and Coverage fields on EquipmentTagState. Build 0/0, tests 88/88, localization 0/0.

- L57: Pre-B2.4 slice 4: unified ground candidate filtering in EquipmentStockService (GroundThings/FirstReachable); renamed the misleading FindAvailableInventoryThings to FindMapItemsForInventory. Build 0/0, tests 88/88, localization 0/0, installed AEFFB56E.

- L58: B2.4 first inventory slice: apparel in pawn inventory is now an Equip now source; plan availability checks inventory first, and inventory pieces are placed for a Wear job through PrepareInventoryApparelForWear. Primary/inventory lamps and reserve switch remain pending. Build 0/0, tests 88/88, localization 0/0, installed 5FCF4F2B.

- L59: Equip now clears prior tracked jobs before rebuilding; added candidate-source and worn-block diagnostics. Inventory and worn selection remain pending runtime verification. Build 0/0, tests 88/88, localization 0/0, installed D0E02402.

- L60: Added unconditional EquipProbe log lines for cancelled jobs, worn count, inventory count, selected Def, and inventory/ground source to diagnose ground preference; installed 309111D2.

- L61: Ground/inventory candidate filters now reject both Thing.Forbidden and IsForbidden(pawn). EquipProbe evidence showed inventory source was working; PrepareInventoryApparelForWear explains inventory shrinkage by moving selected apparel to the ground. A direct wear-from-inventory job remains the next API task.

- L62: EquipProbe confirmed inventory source was used while inventory had matching pieces; after selected apparel were moved out, source fell back to ground. Thing has no Forbidden field; keep IsForbidden(pawn) as the API gate and add a probe later if needed. Build 0/0, tests 88/88, localization 0/0, installed 795D5BAE.

- L63: Forbidden gate now uses ForbidUtility.IsForbidden(Thing, Faction) so drafted pawns cannot bypass it; equipment candidates also reject biocoded items not coded to the pawn. Inventory-primary source/status remains B2.4 pending. Build 0/0, tests 88/88, localization 0/0, installed A8712598.

- L64: Inventory apparel ignores the map forbidden flag by design (already held by the pawn); preparing an inventory piece clears forbidden after placing it for the Wear job. Ground remains faction-forbidden gated. Build 0/0, tests 88/88, localization 0/0, installed E4A6EDEC.

## Wear-from-inventory job design (B2.4)

Vanilla `JobDriver_Wear` cannot wear an item inside `pawn.inventory`:

```text
TryMakePreToilReservations -> Reserves TargetA
Notify_Starting            -> EquipDelay duration
MakeNewToils               -> GotoThing(TargetA)
                             FailOnDespawnedNullOrForbidden
                             delay + unequip conflicts
                             pawn.apparel.Wear(apparel, true)
```

`GotoThing` requires a spawned target; `Wear` itself does not pull the item out
of inventory. That is why the current workaround removes/places the item on the
ground before creating a vanilla Wear job.

Recommended: a custom `JobDriver_WearFromInventory` with the same timing and
conflict behavior, but without `GotoThing`:

```text
TryMakePreToilReservations -> true (owned item)
Notify_Starting            -> same EquipDelay
Toil delay                 -> same progress bar
Tick conflicts             -> same TryUnequipSomething copy
Completion                 -> verify inventory contains apparel
                              remove from inventory
                              pawn.apparel.Wear(apparel, true)
                              restore inventory if removal/Wear fails
```

Interrupted jobs leave the apparel in inventory; no item disappears. Ground
Wear jobs stay vanilla. Add a custom `JobDef` XML with a driver class and update
`BuildApparelJobs`, `OrderJobs` and `EquipmentDressTracker` to recognize the
custom def as a Wear job.

Open: whether to reserve the inventory item, how to expose the progress-bar
target, and whether the direct inventory menu reuses the same driver.

## Wear-from-inventory job modes (advanced job)

Reference: vanilla `JobDriver_Wear` is the functional baseline for timing and
conflict handling; its `GotoThing` is the only reason it cannot target inventory.

One driver with two JobDefs is enough:

```text
OrderedWork_WearFromInventory_Drop
OrderedWork_WearFromInventory_Store
```

The driver reads the JobDef to choose replacement behavior. Reserve no map
target; the apparel is already owned. Use the same `EquipDelay` calculation and
the same unequip-buffer timing as vanilla.

### Drop mode

```text
at completion:
  remove target from inventory
  pawn.apparel.Wear(target, dropReplacedApparel: true)
```

Old worn apparel is dropped with vanilla semantics.

### Store mode

```text
at completion:
  remove conflicting worn apparel
  put each old piece into pawn.inventory
  remove target from inventory
  pawn.apparel.Wear(target, dropReplacedApparel: false)
```

If inventory cannot accept an old piece, choose an explicit fallback; recommended
drop to ground rather than delete it.

### Cancel / destruction

- Cancel before completion: target remains in inventory; old pieces already
  removed are not restored.
- Target leaves inventory or is destroyed: job stops; no target recreation and
  no restoration of old pieces.
- Job completes but `Wear` fails: restore target to inventory if possible.
- Never delete the target just because the job was cancelled.

Tracker and `OrderJobs` must recognize both custom JobDefs as wear jobs.

## Wear-from-inventory queue granularity

Use one custom Wear job per apparel. Do not batch multiple pieces into one job.

```text
selection 1 -> job 1 -> target apparel 1
selection 2 -> job 2 -> target apparel 2
selection 3 -> job 3 -> target apparel 3
```

`BuildApparelJobs` emits the jobs in plan/ExecutionOrder order; RimWorld
executes them sequentially. This gives the natural "one piece at a time" feel
and keeps each target/replacement outcome independent.

Rules:

- each job keeps its own target apparel and its own mode (drop/store replacement);
- distinct selections must reference distinct inventory items; deduplicate
  targets before building jobs;
- a cancelled job leaves its target in inventory and does not restore pieces
  already removed by earlier jobs;
- a destroyed/dropped target ends that job only; queued jobs may continue unless
  the player presses Equip now again, which cancels all tracked jobs;
- each job uses its own EquipDelay and conflict-removal delay; total dressing
  time is the sum of the jobs, not one global timer.

## Wear job targets and duplicates

Never identify a Wear target by DefName alone; multiple copies may share it.
Use the runtime `Thing` reference and, for logs/read models, its unique load ID
(`Thing.GetUniqueLoadID()`); `thingIDNumber` is enough for a local used-set.

Job build:

```text
usedTargets = HashSet<int>
for each apparel selection:
  find best available Apparel not in usedTargets
  if none: skip the job
  usedTargets.Add(apparel.thingIDNumber)
  create Wear job with that exact Apparel
```

This prevents two jobs from targeting the same instance. Two cells needing the
same Def consume two different copies; if only one copy exists, the second job
is not created.

A queued job must still revalidate at start and completion:

```text
inventory target: pawn.inventory.innerContainer.Contains(target)
ground target:    !target.Destroyed && target.Spawned
```

If the target is no longer available, end that job as Incompletable. Do not
recreate the target. Do not restore already-removed old apparel; earlier jobs
remain committed.

## Replacement handling inside the wear job

Replacement is a phase of the same wear job, not a separate job.

```text
Job = one target apparel
  -> wait/equip delay
  -> remove/replace incompatible worn pieces
  -> wear target
  -> end
```

Two JobDefs share one driver:

```text
WearFromInventory_Drop   -> old pieces drop to ground
WearFromInventory_Store  -> old pieces go to pawn inventory
```

The old-piece behavior is selected by the JobDef, not by enqueueing a separate
RemoveApparel job. Keeping it in the wear job preserves:

- the sum of target EquipDelay + incompatible old-piece delays;
- the per-tick unequip buffer;
- cancellation semantics: already removed pieces stay removed;
- target persistence: target remains in inventory until completion.

Drop mode uses `pawn.apparel.TryDrop` with vanilla forbid semantics. Store mode
removes the piece from `wornApparel` and tries `innerContainer.TryAdd`; if that
fails, use an explicit fallback (recommended: drop, never delete). A forced
piece must not be removed; the job should stop safely.

## Force semantics for wear jobs

Separate two axes:

1. **Existing forced worn piece**: player-owned lock; normal tag/Equip now jobs must not remove it.
2. **Newly worn target**: only a player-forced action marks the target forced after successful wear.
   Tags and normal Equip now leave the target unforced.

Job matrix:

```text
tag / Equip now
  target not forced
  forced old conflict -> do not start; report blocked; wait for unforce/tag change

manual force-wear from inventory
  job.playerForced = true
  target forced after successful wear
  forced old conflict -> require unforce; do not silently override
```

Do not make the job loop/fail repeatedly while the forced old piece remains.
Prefer not creating the job and showing the block. A queued job that becomes
blocked still stops safely without restoring old pieces.

On cancellation, destruction or unavailability, the job ends without setting
the new target forced. Vanilla `JobDriver_Wear` already sets forced only when
`job.playerForced` succeeds; copy that rule.

## Wear eligibility and forced matrix

Keep eligibility outside the JobDriver:

```text
BuildApparelJobs / WearEligibility.CanWear(pawn, apparel, context)
  body parts        -> ApparelUtility.HasPartsToWear
  age stage         -> apparel.developmentalStageFilter
  gender            -> apparel.gender
  biocoded          -> CompBiocodable.CodedPawn
  current conflicts -> ApparelUtility.CanWearTogether
  forbidden target  -> inventory ignores map flag; ground respects faction
```

JobStart and completion revalidate; invalid -> `EndJobWith(Incompletable)`. Do not
queue an auto job that is already blocked.

Automatic tag / Equip now:

```text
forced old conflict -> do not create job
new target remains unforced after success
```

Manual force-wear from inventory:

```text
job.playerForced = true
forced old conflict -> allowed to replace old forced piece
new target becomes forced after success
```

Manual force still cannot bypass body, age, gender or biocoded checks. On cancel,
failure or target loss the new piece is not forced. A normal auto job must never
remove a forced old piece; a manual forced job may explicitly replace it.

Only one eligibility helper and two JobDefs (drop/store) should exist; do not
add a class per incompatibility.

- L65: Implemented custom WearFromInventory job driver + two JobDefs (drop/store), eligibility helper, inventory target dedupe, forced-target semantics, tracker/order recognition, and direct inventory action. Installed 3A5CF56F plus Defs/JobDefs/EquipmentJobs.xml; runtime test pending.

- L66: Added unconditional WearJob logs for start, unavailable, forced-old block, replacement mode, completion and wear failure. Build 0/0, tests 88/88, localization 0/0; install blocked because RimWorld PID 13692 was running.

## Clothing retention and autonomous work wardrobe

Current custom wear job works; next decide the default retention policy.

Recommended defaults:

```text
Equip now / gizmo:
  old apparel -> pawn inventory (Store)
  if inventory cannot accept -> drop + forbid
  optional explicit "drop instead" action/menu
```

Why store by default: avoids leaving clothes where another pawn can take them.
The dropped fallback must be forbidden so another pawn cannot silently claim it.

Generalize the custom driver target support:

```text
target in pawn inventory -> remove at completion
target spawned on ground  -> wear as vanilla
```

This lets Store mode apply to both inventory and ground targets without adding a
third job. Keep the Drop mode for explicit player choice.

### Autonomous work wardrobe (B4 outline)

Use the same job primitives, not a new system:

```text
before work:
  remember current apparel
  equip work set, storing the old apparel in inventory

after work:
  re-equip remembered apparel from inventory
  store or drop the work apparel
```

This is a job chain in B4, not a second wardrobe resolver. If remembered apparel
is gone, do not recreate it; continue with the current valid plan.

Open decisions: whether the default is always Store, whether fallback drop is
forbidden, and whether "drop instead" belongs in the gizmo or the row menu.

## B2.4 execution checklist

### B2.4.1 Retention policy

- Default `Equip now` / gizmo: Store replaced apparel.
- Store fallback when inventory cannot accept: drop and forbid.
- Explicit "equip and drop" option uses the Drop job.
- Generalize the custom driver target: inventory or ground target.
- Keep one driver and two JobDefs.

### B2.4.2 Action menus

Inventory actions live in one compact action group:

```text
Fill required inventory
Drop non-required inventory
Drop all inventory
```

`Drop non-required` means inventory items not demanded by the current plan,
override, primary, or pending job. It must not drop the primary weapon or a
piece reserved for a job. `Drop all` is the explicit dangerous action.

Equip options:

```text
Equip now (store replaced)   default
Equip now and drop replaced  explicit
```

Show the same two labels wherever an inventory apparel/weapon row can be
equipped. The existing `collectReplaced` flag maps to Store; false maps to Drop.

### B2.4.3 Remaining read model

- E/C projections and hand/inventory availability.
- Primary source from inventory before ground, with forced/tag precedence.
- Per-tag reserve switch and target arithmetic.
- Status lamps consume the same read model.

### B2.4.4 Verification

Test default Store, explicit Drop, forbidden fallback, non-required drop,
target loss/cancel, forced old, forced new, duplicate copies, and
biocoded/body/age rejection before B2.5 visual work.

- L67: B2.4.1 implementation: WearStore is now default for Equip now, gizmo and direct apparel equip; custom driver accepts inventory or ground targets, reserves ground targets, stores old apparel with forbidden fallback, and keeps WearDrop explicit. Build 0/0, tests 88/88, localization 0/0, installed 2953E1D7.

- L68: Fixed ground-target wear: FinishWear only removes the target from inventory when it is actually held there; spawned targets now proceed to Wear. Logs showed target remove failed for ground targets with no old apparel. Build 0/0, tests 88/88, localization 0/0, installed 6D41A47D.

- L69: Custom wear path now distinguishes inventory vs ground at start: ground targets get GotoThing; inventory targets do not. If an inventory target is dropped mid-job, the job ends instead of teleporting/ghosting. Cropped left half of equipment_gizmo.png to Textures/UI/Gizmos/equipment_gizmo.png (128x128, 4px padding). Build 0/0, tests 88/88, localization 0/0, installed 6632AE44 plus texture.

- L70: Wired the gizmo to Textures/UI/Gizmos/equipment_gizmo.png (cropped left half, 128x128), with TexButton.Info fallback. Installed 5CE06620 plus texture.

- L71: Added a player-only Cancel equipment gizmo backed by EquipmentDressTracker.HasManual/CancelManual. Automatic pre-work jobs are registered non-manual and cannot be cancelled by this gizmo. Installed E10A7C09 plus texture.

- L72: Drop-all now cancels manual equipment jobs before dropping; per-item drop cancels only the matching manual target. Installed 8423D4B7 plus texture.

- L73: Separate source-aware JobDefs (inventory/ground × drop/store). A job created from inventory now fails if its target leaves inventory instead of reclassifying as ground and walking. CancelSet removes queued jobs before ending current to avoid starting the next cancelled job. Installed D5846C78.

## Header job strip and vanilla cancel

Vanilla cancel only understands vanilla's current/forced job view; it does not
know the tracker's manual set, source-aware Wear job defs, RemoveApparel jobs,
or the distinction between manual and autonomous pre-work. Keep our own cancel
control, but align its visuals and behavior with vanilla.

Header job strip (B2.4.6):

```text
current job
queued jobs (compact list)
Cancel equipment button
```

Show all current/queued work for context, but mark our tracked jobs and enable
cancel only when `EquipmentDressTracker.HasManual(pawn)`. Cancel calls the same
`CancelManual` operation as the gizmo. The control is disabled otherwise.

Shift-click behavior:

```text
normal click -> cancel prior manual jobs and start now
shift-click  -> enqueue without cancelling existing jobs
```

This is implemented for Equip now/gizmo; the same rule should apply to future
direct actions where RimWorld supports queueing.

Remove worn apparel and store/drop jobs must register as manual jobs so the
header/gizmo cancel clears them too.

- L74: Implemented shift-click queueing for Equip now/gizmo, registered RemoveApparel/direct equip jobs as manual, and planned B2.4.6 header job strip. Installed 2EBE8748.

## Queued equipment intents

Current shift-click behavior queues concrete jobs built at click time. If the pawn changes clothes or inventory before those jobs start, the queued snapshot is stale. That is expected from the current implementation, but not the desired behavior.

Recommended fix:

```text
shift-click -> enqueue an EquipmentIntent/meta job
meta job starts -> rebuild the plan from the pawn's current state
then enqueue the concrete jobs
```

Rules:

- direct click can keep the immediate path;
- one meta intent per user action;
- cancel gizmo/header treats the meta job as manual;
- preserve radius/whole-map and replacement mode in the intent;
- no per-tick rescan; rebuild once when the intent starts.

Open: where to persist the intent parameters across save/load (a small serialized request or JobDriver fields). Do not use a static dictionary that is lost on load.

This belongs before or with the header job strip (B2.4.6), because both expose queued work.

- L75: Added header job strip: current job, queued count, queue tooltip and disabled/enabled Cancel button wired to CancelManual. Installed 917DC2F7.

- L76: Header split into gear/jobs/set sections; removed Current gear title; cancel uses UiButtonBar disabled style; job strip shows current, queue count, tooltip and cancel. Installed 8AC58BD8.

- L77: Header polish: forced count reads vanilla forced apparel; Active Work shows only the work type; queue shows first queued job beside Cancel; Cancel uses UiButtonBar disabled style and cancels player-forced jobs plus our manual jobs. Installed 4559ECFA.

## Worn pieces summary view (B2.6)

A second, simpler view of actual worn apparel. It does not replace the Cells
coverage view; it sits beside it.

```text
Cells    -> exact coverage, reservations, alternatives
Worn     -> one row per actually worn apparel
```

Recommended placement: a `Cells / Worn` toggle inside the existing Cells panel.
Do not add a new detail tab yet.

Each row shows:

```text
icon + label
quality + durability
owned/attribute cells
owner tag/set if it comes from the plan
forced lock state
pending indicator only if useful
```

Actions:

```text
Store in inventory
Drop
Force / Unforce
Info
```

Rules:

- only actual `pawn.apparel.WornApparel`; no primary or inventory;
- sorting by apparel layer/body slot, then label;
- multi-cell apparel appears once, with its full cell coverage in tooltip;
- a forced piece shows a lock; remove/store requires unforce or explicit confirmation;
- pending wear jobs are not shown as worn; they can appear as a separate small
  pending section only if the UI stays simple.

This is a summary/interaction view, not a second resolver. Reuse the current
`EquipmentPlan`, `EquipmentTagState`, `RemoveWornApparel`, `ForcedHandler`, and
`UiCard`/`UiScrollPane`.

Open: whether forced removal asks for unforce or confirms a direct override;
whether pending rows belong in the same list.

- L78: B2.4.2 first slice: inventory header has Fill required; direct apparel menu now defaults to Wear (store replaced) and offers Wear and drop replaced; FillRequiredInventory uses the current plan and existing TakeInventory jobs. Installed 3B740D52.

- L79: Inventory header collapsed to a More menu with Fill required / Drop non-required / Drop all. Drop non-required derives required Defs from current plan targets and ignores dynamic/fixed retention. Direct apparel default uses Store replaced; drop is explicit. Installed AE38B1B2.

- L80: Drop all now uses CancelAllAndForced: clears tracked automatic/manual jobs and player-forced current/queued jobs before dropping. Build 0/0, tests 88/88, localization 0/0; install blocked by RimWorld PID 1608.

- L81: Inventory More is always openable with disabled entries for impossible actions; Fill enables only when Missing>0; Drop non-required enables only for non-required Defs; Drop all enables only with inventory. Added Wear planned apparel to cells menu using EquipApparelOnlyNow. Installed 0A81838E.

- L82: Shift-click Equip now now queues a deferred EquipmentIntent JobDef; at execution it rebuilds the plan against current state, registers concrete jobs, and inserts them before later queued work. Installed 0702A533 plus JobDef.

- L83: Deferred RemoveAllWorn intent for shift-click Drop all equipped/Store all: it snapshots worn pieces only when the intent starts, so newly worn vanilla helmets are included. Installed E0908956 plus two JobDefs.

## Equipment action consistency audit

Current behavior is mixed:

```text
Equip now / gizmo        normal: cancel manual + start
                         shift: deferred intent + replan
Wear planned apparel     normal only; concrete jobs
Fill required            immediate force; no shift path
Drop all inventory       immediate destructive action
Drop all/store worn      normal: immediate; shift: deferred intent
Wear apparel (inventory) direct TryTakeOrderedJob; no shift path
Equip weapon             direct TryTakeOrderedJob; no shift path
Remove one apparel       direct StartJob/queue depending caller
Take inventory           direct TryTakeOrderedJob
```

Recommended split:

1. **Plan-based actions** need deferred intents:
   `Equip now`, `Wear planned apparel`, `Fill required`, `Remove/store all worn`.
2. **Single-target actions** keep concrete jobs but must support queue mode:
   `Wear apparel`, `Equip weapon`, `Remove one`, `Take inventory`, `Drop primary`.
3. **Destructive actions** (`Drop all`, `Drop non-required`) stay explicit and immediate;
   do not silently queue them behind other work.
4. One scheduler helper accepts:
   `Immediate`, `Queue`, `Autonomous`.
   Immediate may cancel the relevant manual batch; Queue never cancels; Autonomous never
   touches manual jobs.
5. Every concrete job revalidates its target at start. If the target is invalid,
   end that job without restoring already-committed changes.

Do not build a class hierarchy or a generic job framework. One scheduler and three
modes are enough.

- L84: Single-target actions can now queue with shift: EquipPrimaryNow, TakeInventoryNow, EquipApparelFromInventory, FillRequiredInventory, Wear planned apparel; DropPrimary registers for cancel; Drop all/NonRequired remain explicit. Installed 76ABCCFB.

- L85: Consistent single-target/plan queueing: EquipFromInventory is now a custom delayed job with inventory target, stores old primary, validates biocode and target, accepts shift queue; DropPrimary tracked. Installed FCAD0E50 plus JobDef.

- L86: Restored inventory card tooltip registration; primary inventory lookup remains pending because BuildPrimaryJobs still uses ground only. Build 0/0, tests 88/88, installed 6A8C5C3D.

- L87: BuildPrimaryJobs now searches pawn inventory before ground for the selected tag primary, using the custom EquipFromInventory job and biocode filter; ground stays vanilla Equip. Vanilla TakeCountToInventory has no delay; JobDefOf.TakeInventory supports takeInventoryDelay. Installed 98930792.

- L88: Primary pending ghost now recognizes custom EquipFromInventory; OrderJobs matches both equip defs; added PrimaryProbe log for current/alternatives. Build 0/0, tests 88/88, installed 2A6A2C0A.

- L89: Primary alternatives now respect order: current primary only stops at the first matching alternative; a held fallback is upgraded when a higher alternative is available. PrimaryProbe log confirms current/alternatives. Build 0/0, tests 88/88, installed 7C3A9F3E.

- L90: Primary force UI added: right-click primary card to Force/Unforce a Def via primary_equipment override; forced card uses green outline and tooltip. Resolver already prioritizes this override. Installed D6AFA2B7.

- L91: Primary force fallback B + visuals: force searches tags when the forced Def is unavailable; primary hover is inner, selection/forced outer (forced red); empty primary tooltip/menu exposes forced Def and Unforce. Weapon stat scoring remains pending. Installed 5B0C9A43.

- L92: Primary force visuals/fallback/upgrade: red/mismatch orange/expanded borders, inner hover; forced fallback to tag primaries; forced no-weapon tooltip and Unforce; same-Def weapon quality upgrade now queues a better copy. Weapon stat scoring still pending. Installed 9C4D7A13.

- L93: Weapon scoring first pass: copies of the same Def are ranked by ranged damage/burst, warmup/cooldown, average accuracy, AP multiplier and range multiplier; melee uses MeleeWeapon_AverageDPS. FindInventoryEquipment/FindAvailableEquipment and same-Def upgrades use it. Installed E3C8F5A1.

- L94: Weapon copy ranking now puts quality before computed combat score, then score, then durability/distance; this prevents a lower-quality material copy from winning on a narrow stat weight. Installed 4E4A7D22.

- L95: Weapon ranking restored to score first, quality tie, then durability/distance; quality is not an absolute winner. Installed 2B3B1A7D.

- L96: Weapons no longer use durability as a ranking or replacement criterion; score then quality only. A 1-point durability difference can no longer cause weapon churn. Installed 82C1B7A4.

## B2.5 prerequisites (investigation)

The dual-lamp/pending-preview UI cannot be built from `EquipmentTagState` yet.

Missing model:

- `PrimaryOwnerSetId` / per-tag primary status. The resolver only keeps one
  global `PrimaryEquipmentDefName`; lower-tag primaries are inventory counts
  without their source tag.
- Per-tag inventory provenance. `InventoryPlanEntry` knows target/carried/
  equipped but not which tag contributed the target.
- `EquipmentTagState` only measures apparel; primary and inventory coverage
  need their own status fields.
- Pending preview needs a deduplicated list of pending DefNames per tag,
  excluding body parts and capped for tooltip display.

Define status separately for:

```text
Apparel
Primary
Inventory
```

Then aggregate the two lamps. Do not overload the existing apparel status enum.

- L97: Added WeaponProbe logs with current/candidate quality, stuff, HP and score to diagnose primary churn; installed 7D5B4C2E.

- L98: Melee weapon score no longer uses context-dependent MeleeWeapon_AverageDPS; it derives DPS from tool power, quality damage multiplier, stuff sharp/blunt multipliers and material cooldown. This makes held/inventory/ground copies comparable. Installed 71D3C9B2.

- L99: B2.5 data prerequisites: primary owner/contributors and inventory source-set provenance added; EquipmentTagState now carries PrimaryCoverage and InventoryCoverage. Build 0/0, tests 88/88, installed 8D3C8A0F.

- L100: B2.5 UI slice: two tag lamps (apparel; primary+inventory), aggregate row status, lamp tooltip, primary/inventory coverage provenance. Installed 6E9DF1B5.

- L101: Empty primary/inventory requirements are now vacuously Complete rather than Inactive, preventing a tag with only apparel from showing a false yellow lamp. Empty tags stay Inactive. Installed 2D7A2B9C.

- L102: B2.4.3 target arithmetic now counts an equipped primary (entry.Equipped) when checking inventory demand, so a primary held in hand no longer spawns a duplicate TakeInventory job. Lamps now use white borders with A/P marks and a full-row localized tooltip; added English/Spanish/SpanishLatin lamp strings. Build 0/0, tests 88/88, localization 0/0.

- L103: Forced apparel now comes from vanilla forcedHandler.ForcedApparel instead of legacy persisted forced_apparel overrides, so unlocking a forced bag stops the resolver from reserving its slot. Fixed lamp tooltip localization keys to TagTooltip.* and ran scripts/verify-localization.ps1. Build 0/0, tests 88/88, localization 0/0.

- L104: Localization checker now also detects the bare T wrapper used by UI views, closing the blind spot that let TagTooltip.* keys pass verification while absent. verify-localization.ps1 passes 0/0.

- L105: Tag coverage treats a forced plan selection that matches a tag alternative as covered (ForcedCells), so a locked in-list piece yields Complete/Contributing instead of Pending. WornBlocksSelection now lets the plan replace a different Def at equal priority; stats only choose between copies of the same Def, fixing the worn bag blocking the planned turret. Build 0/0, tests 88/88, localization 0/0, installed 2982F715.

- L106: Inventory availability is now populated after resolution, so an equipped primary counts as stock and no duplicate TakeInventory is planned. Manual apparel/weapon/take actions cancel tracked prior equipment jobs before starting; CancelAll removes queued jobs before ending the current one. Forced primaries mark their owning set complete. Build 0/0, tests 88/88, localization 0/0.

- L107: Primary coverage now marks a tag contributing when the resolved primary Def is one of its alternatives, even when another tag owns the slot. Build 0/0, tests 88/88, localization 0/0.

- L108: Primary lamp coverage now uses the actually equipped primary (Complete only when the planned primary is equipped; a different listed primary is Contributing; planned-but-not-equipped is Pending). Manual equipment actions now stop unrelated current work before starting, not only tracked jobs. Build 0/0, tests 89/89, localization 0/0.

- L109: Apparel diagnostics added for forced/worn/eligibility/job decisions; lower-priority worn alternative now contributes but does not make a tag complete when another alternative is planned. Build 0/0, tests 89/89, localization 0/0.

- L110: Planner availability now includes already-worn apparel, so a set alternative that is currently worn is a valid fallback instead of a missing item. Worn priority no longer uses the 99/Max sentinel for unknown pieces; priority diagnostics added. Manual direct actions also clear the job queue before StopAll. Build 0/0, tests 89/89, localization 0/0.

- L111: Root fix: WornBlocksSelection returned true for BOTH block and replace, while the caller read true as block. Inverted the allow/replace branches; a higher-priority candidate or a different planned alternative now proceeds. Added stationary StopDead for inventory wear. Build 0/0, tests 89/89, localization 0/0.

- L112: Same-Def apparel replacement now compares quality first, so a legendary worn copy is not replaced by a masterwork/stock copy. Ground/inventory candidate ordering also prefers quality before protection. Build 0/0, tests 89/89, localization 0/0.

- L113: Apparel candidate selection now compares inventory versus ground for the same Def instead of blindly preferring inventory. Same-Def replacement uses quality first, then protection; ApparelCompare logs include quality/protection. Build 0/0, tests 89/89, localization 0/0.

- L114: Ground apparel jobs are ordered farthest-to-nearest (inventory jobs keep their positions); a lower worn alternative or a different primary is now Pending rather than Contributing when the plan has an actionable higher choice. Build 0/0, tests 89/89, localization 0/0.

- L115: Apparel comparison now uses stats, then wearable durability floor, then quality; ground/inventory candidates use pathfinding cost (walls included) and ground jobs execute farthest-to-nearest. Inventory stock selection ignores durability. Build 0/0, tests 89/89, localization 0/0.

- L116: Ground wear now chooses a greedy nearest-neighbour route: first target from the pawn position, then each next target from the previously worn item location. Uses path cost, not Euclidean distance. Build 0/0, tests 89/89, localization 0/0.

- L117: Apparel purpose order is armor, comfort, durability floor, quality, then path; weapons use DPS, accuracy, penetration, range, quality (no durability). Build 0/0, tests 89/89, localization 0/0.

- L118: Inventory apparel selection also uses armor/comfort before quality; primary weapon comparison uses DPS, accuracy, penetration, range, quality. Build 0/0, tests 89/89, localization 0/0.

- L119: Inventory apparel/weapon selection now uses durability as a reserve-quality criterion; other item types ignore durability. Inventory ground search and primary ground search use path cost. Build 0/0, tests 89/89, localization 0/0.

- L120: Inventory wear jobs now execute first; ground wear follows the nearest route; drop/remove/drop-primary actions stop the prior current job. Build 0/0, tests 89/89, localization 0/0.

- L121: Apparel More menu now disables lock/drop/store actions when no worn apparel. Job audit fixes: forced old cleared during manual replacement, old weapon re-equipped if inventory+map storage fail, old apparel re-worn if inventory+map fallback fails. Build 0/0, tests 89/89, localization 0/0.

- L122: Apparel More menu disables lock/drop/store without worn apparel. Job audit: CancelFor/CancelAllAndForced/CancelManualAndForced remove queue before ending current; forced old cleared on manual replacement; fallbacks avoid losing swapped apparel/weapons in full inventory/caravan. Build 0/0, tests 89/89, localization 0/0.

- L123: B2 closed as completed and refreshed against current behavior: copy comparison, force/primary fallback, inventory reserve durability, forbidden semantics and path-based ground search. B5 refactor plan added with behavior-preserving slices and acceptance criteria.
- L124: Equip now now asks vanilla `JobGiver_OptimizeApparel` for one free-cell Wear job and rejects any target whose apparel footprint overlaps a tag-managed cell. Build 0/0, tests 89/89, localization 0/0.

- L125: B5.2 started: `EquipmentComparers.cs` now owns apparel armor/comfort/durability/quality and weapon DPS/accuracy/penetration/range/quality ordering; stock service keeps compatibility wrappers. Build 0/0, tests 89/89, localization 0/0.

- L126: B5.3 complete: `EquipmentCandidateSelector` owns apparel source precedence; `PathCostCache` is shared by apparel/ground/inventory searches and the ground route, preventing repeated pathfinding for the same target/cell. Build 0/0, tests 89/89, localization 0/0.

- L127: B5.4 started: `EquipmentJobFactory` owns intent/wear/equip/take/remove/drop Job construction; execution paths no longer call JobMaker directly except through the factory. Build 0/0, tests 89/89, localization 0/0.

- L128: B5.4 planner initial slice: `EquipmentJobPlanner.BuildDressJobs` now owns plan/selection orchestration; `EquipmentExecutionService.BuildDressJobs` delegates to it. Job-building helpers remain in place for the next split. Build 0/0, tests 89/89, localization 0/0.

- L129: B5.4 planner slice 2: `EquipmentJobPlanner` now owns apparel job planning and inventory job planning; ExecutionService keeps thin delegates. Inventory search now receives the shared PathCostCache. Build 0/0, tests 89/89, localization 0/0.

- L130: B5.4 planner completed for apparel, inventory, primary, vanilla, and job ordering. ExecutionService now delegates; line count dropped from 1109 to ~731. Worn/forced apparel policy helpers remain for the next slice. Build 0/0, tests 89/89, localization 0/0.

- L131: B5.4 completed and B5.5 started: shared apparel policy helpers moved to `EquipmentJobPlanner`; `EquipmentJobScheduler` now owns current-work stop and queue handoff. ExecutionService is ~545 lines. Build 0/0, tests 89/89, localization 0/0.

- L132: B5.5 scheduler facade complete: all public cancellation callers use `EquipmentJobScheduler`; queue removal still precedes ending the current job. Build 0/0, tests 89/89, localization 0/0.

- L133: B5.6 transfer service extracted: current weapon storage, old apparel store/drop and failed-wear return now live in `EquipmentTransferService`; both inventory job drivers call it. Build 0/0, tests 89/89, localization 0/0.

- L134: B5.7 UI availability extracted: `EquipmentActionAvailability` owns assigned-set and worn-apparel checks; gizmo uses it without building a plan/catalog. Build 0/0, tests 89/89, localization 0/0.

- L135: B5.8 optimization: equipment probes route through `EquipmentDiagnostics` and are off unless the Equipment log category is enabled; PathCostCache is shared across all equipment searches and route ordering. Build 0/0, tests 89/89, localization 0/0.

- L136: B5 audit cleanup: removed unused wrappers/helpers (`CompareApparel`, `ApparelUsable`, `FindBestApparel`, `HasWornApparel`). Installed DLL, Core and all language files verified identical to source. Build 0/0, tests 89/89, localization 0/0.

- L137: B5.4 planner split completed into EquipmentApparelPlanner, EquipmentPrimaryPlanner, EquipmentInventoryPlanner and EquipmentJobOrderer; EquipmentJobPlanner is orchestration-only at ~71 lines. B5 audit verified source/installed DLL, Core and languages; removed dead helpers. Build 0/0, tests 89/89, localization 0/0.

- L138: Batch status refreshed: B5 marked complete/reference, B3 is the next active functional batch, B4 deferred until B3 is stable. B3 test focus documented. No code change in this step.

- L139: Lock semantics reviewed and encoded: apparel auto-planning respects the vanilla forced lock; primary keeps a locked in-hand Def without upgrading copies, searches the best-quality copy when absent, and only then falls back to tag primaries. Build 0/0, tests 89/89, localization 0/0.

- L140: B3 gizmo actions implemented: left click equips selected pawns; right-click menu uses config radius, +50%, +100% and whole map; area-disabled left click uses whole map; open tab targets the first selected pawn. Added localized +50/+100 labels. Build 0/0, tests 89/89, localization 0/0.

- L141: B3 validated. Gizmo behavior matches the approved list: selected-pawn click, config/50%/100%/whole-map float, area-disabled whole-map click, first-selected tab. B4 basic autonomy is next; B6 stands/tables remains design-gated with no code.

- L142: B3 code review: no security/crash issue found. Hardened `EquipmentJobScheduler.StopCurrentWork`: it now ends only the original current job and preserves unrelated queued work, while still removing tracked equipment jobs queue-first. Build 0/0, tests 89/89, localization 0/0.

- L143: Manual equipment actions now start immediately with `StartOrQueue`; only shift enqueues. Autonomous callers still preserve unrelated queued work via `StopCurrentWork`. Build 0/0, tests 89/89, localization 0/0.

- L144: B4 autonomy plan recorded. Adopted only the safe interval/dedupe/queue patterns from the PA Compact Reload backup; no code will be copied from that mod. Order: gates, interval trigger, plan reuse, non-interrupting queue, hysteresis, tests. B6 stands/tables remain separate.

- L145: B4.1/B4.2 started: autonomous idle dressing evaluates every 180 ticks, gates non-colonist/dead/downed/drafted/mental/no-map/player-forced/equipment-pending, uses the existing planner with whole-map search, and only enqueues jobs (no interruption). Work-triggered range limiting and hysteresis remain next. Build 0/0, tests 89/89, localization 0/0.

- L146: B4 forced-work cooldown added: active/queued player-forced jobs keep resetting a 600-tick autonomy timer, so an autonomous dress cannot double-trigger immediately after a forced dress. B4.3 work-range path already uses `wholeMap:false` + config radius; idle autonomy uses whole map. Build 0/0, tests 89/89, localization 0/0.

- L147: B4.3 clarified and logged: WorkType pre-work remains bounded by config radius and logs trigger=work-type/radius/wholeMap=false. Civilian/work clothing storage, restore and stand/zone placement are explicitly B6, not B4.3. Build 0/0, tests 89/89, localization 0/0.

- L148: B4.3 fix: `ChopTree` added to the pre-work allowlist, so assigned Plant Cutting equipment runs before chopping. Added unconditional pre-work begin/skip logs (work, job, forced) for direct test visibility; Build 0/0, tests 89/89, localization 0/0.

- L149: B4.3 broadened: pre-work is no longer a hard-coded work-giver allowlist; every WorkType job can trigger dressing (Haul, firefighting/emergency, ChopTree and mod worktypes included), still using config radius. B6 will replace the single radius with per-worktype rules. Build 0/0, tests 89/89, localization 0/0.

- L150: Log diagnosis: the tested DLL was old (`A41FA579`) while source had the broad WorkType change (`0BA4307C`). The observed `work=PlantsCut job=HarvestDesignated` was skipped by the old allowlist; `PlantsCut` (not `ChopTree`) is the relevant WorkGiver. Install the new DLL after closing RimWorld before judging pre-work.

- L151: Deep pre-work diagnosis: `PlantsCut` is the real WorkGiver for `HarvestDesignated`, not `ChopTree`; the running install was still old (`A41FA579`) while source was broad. Added `allowed` and `no jobs` pre-work logs plus a PlantsCut unit assertion. Installed the new DLL (`D242F42A`). Build 0/0, tests 90/90, localization 0/0.

- L152: Pre-work log diagnosis: `allowed` reached, but `no jobs selections=2` means plan selections existed while all candidates were skipped. Switched apparel probes to direct logs and added selected Def names to the no-jobs line; next run will identify forced/worn/eligibility or missing-stock cause. Build 0/0, tests 89/89, localization 0/0.

- L153: Found the third-time bug: `WornBlocksSelection` still had inverted priority polarity in the moved apparel planner. WorkType rank 3 against a lower-priority worn item was being blocked. Fixed candidate-higher => allow, candidate-lower => block; different Def same priority allowed. Build 0/0, tests 89/89, localization 0/0.

- L154: Vanilla free-cell wear is now ordered after inventory wear and before the ground route instead of being delayed; removed the early return that skipped inventory/vanilla ordering when fewer than two ground jobs existed. VanillaWear logs unconditionally. Build 0/0, tests 89/89, localization 0/0.

- L155: B4.5 hysteresis: autonomy now backs off 1200 ticks after a no-job/failure result and 600 ticks after queueing, in addition to the forced-work cooldown. Avoids repeated plan builds and duplicate dress attempts. Build 0/0, tests 89/89, localization 0/0.

- L156: Interruption safety documented. Pre-work runs before the new job starts, autonomy only enqueues, and only explicit manual actions may interrupt. Loss-sensitive jobs (tend/feed, surgery, training, haul/refuel/take) are identified for manual caution; target-stored work is resumable.

- L157: Pre-work log review: `allowed` is reached; `no jobs` is now explained by `blockedByWorn` for same-Def copies. Example: legendary lab coat / normal hoodie already worn vs ground copies of the same Def; quality/stats correctly keep the worn copies. No allowlist skip remains. Source and installed DLL both A31A68C5. Need test a work set with a different Def to confirm replacement.

- L158: B4 considered complete after user testing. Next batch is B6 outfit stands/tables, design-gated: anchor model, fallback, capacity, restore transaction and safety tests. No B6 code until B6.1 rules are agreed.

- L159: B6 detailed contract drafted (anchor priority, worktype-session unit, civilian inventory/ground fallback, work-clothes retention by required tags, multi-anchor storage, automatic ritual and tool assessment). No B6 code until B6.B1 decisions are accepted.

- L160: B6 anchor rules adjusted: worktable/bed outrank a mannequin because they are the final destination; movable anchors are scored by walking route with a churn margin, not Euclidean distance. Clothing returns to its origin/nearest origin-side storage before any ground drop. Build 0/0, tests 89/89, localization 0/0.

- L161: B6 enter/exit plan expanded with primary storage for ground equips, required-inventory (medicine) diagnostics, and mod compatibility. Current gap: ground Equip can drop old primary; WorkType inventory targets need explicit missing/present/excess logging. StartJob stays last; fromQueue work jobs need a prework marker rather than blanket skip. Build 0/0, tests 89/89, localization 0/0.

- L162: B6 policy refined: set inventory targets should default Fixed to cap runaway Dynamic stock; weapons always storage-first and never dropped mid-map by default; end-of-work ritual releases work-only inventory/tools while keeping still-required tags; Common Sense/PUAH compatibility is API inspection now, runtime test later. Build 0/0, tests 89/89, localization 0/0.

- L163: B6 decisions closed: only the worktable/bed targeted by the pawn are anchors; mannequin/storage route margin defaults 5% with config up to 100%; Dynamic inventory mode removed in favor of Fixed; old primary goes inventory then unlocked ground at origin; short needs/cooldown do not trigger clothing swaps. Build 0/0, tests 89/89, localization 0/0.

- L164: B7 spec added for primary inventory/require: first primary only is natural stock; secondaries explicit; equipped primary counts toward require; zero-demand primary rows remain as ghosts while a source exists; equipped primary is drop-protected until it enters inventory without demand. Dynamic mode cleanup belongs here. No code yet.

- L165: B7 UI spec added: normal inventory shows primary ghost with its float and carry ghost with a dedicated carry float for living/held/consumable/uncarryable edge cases. Both ghosts are zero-visible while sourced and never create jobs alone. B7 details to be discussed before code.

- L166: B6.B1 anchor foundation implemented: `EquipmentAnchorResolver` resolves only the current job worktable/bed, scores mannequin/container/stockpile by path cost, and pre-work logs anchor kind. Stable checkpoint tagged `v0.3.0-alpha.100-b5-stable`. Build 0/0, tests 89/89, localization 0/0.

- L167: B6.B2 snapshot started: `EquipmentWorkSessionTracker` records civilian apparel at WorkType start without moving items; pre-work calls BeginOrContinue and logs session begin. Restore/mutation remains B6.B5. Build 0/0, tests 89/89, localization 0/0.

- L168: B6.B3 base storage: pre-work now prepends RemoveApparel jobs for civilian pieces not selected by the current plan and not forced; EquipmentTransferTracker sends them to inventory and falls back near the pawn. Anchor-aware storage remains B6.B6. Build 0/0, tests 89/89, localization 0/0.

- L169: Work Control copy/paste requested and queued as B8: row right-click Copy/Paste of compatible WorkTypes, temporary clipboard, add/remove semantics, no schedule-profile mutation. B6.B2/B3 session snapshot and civilian store are installed; B6.B5 restore remains next.

- L170: B6.B5 base restore: StartJob compares the next WorkType with the session; same WorkType continues, different/non-work activity builds Wear jobs for civilian apparel, queues restore first and the next job after. Short activities (Ingest/LayDown/Wait/Goto/Idle/Joy/Meditate) defer restore and keep the session. Build 0/0, tests 89/89, localization 0/0.

- L171: Non-colonist safety: work-tab/cached WorkGiver/Hidden/max-priority paths now require `IsManagedFreeColonist` before altering priority or reordering. Added gizmo radius preview via `FloatMenuOption.mouseoverGuiAction` + map overlay radius ring for normal/+50/+100 and whole map. Build 0/0, tests 89/89, localization 0/0.

- L172: Gizmo preview flash fixed: radius is now drawn every frame while `PreviewRadius` is active, instead of requiring the FloatMenu window lookup; `FloatMenu.PostClose` clears it. Hover should persist until the menu closes or another option changes it. Build 0/0, tests 89/89, localization 0/0.

- L173: Gizmo preview moved from MapInterface GUI to a dedicated `MapComponentOnGUI`; the map component is attached on `Map.FinalizeInit`, draws while preview is active, and `FloatMenu.PostClose` clears it. This should survive the map GUI clear instead of flashing. Build 0/0, tests 89/89, localization 0/0.

- L174: Whole-map preview no longer draws a huge radius ring (it caused `Cannot draw radius ring of radius 500`); map radius options use normal/+50/+100 only. Preview drawing moved to `MapComponentDraw` for stable world-layer persistence. Added `StaticConstructorOnStartup` to `EquipmentMannequinPreview` to fix the Graphic warning. Build 0/0, tests 89/89, localization 0/0.

- L175: Gizmo preview now draws a default radius ring for every selected player colonist when area search is enabled; hovering menu options applies the chosen radius to all selected pawns, and whole-map hover draws no ring. MapComponentDraw remains the stable draw path. Build 0/0, tests 89/89, localization 0/0.

- L176: Preview no longer shows by default on selection. Hovering the equipment gizmo shows the default radius for all selected colonists for a couple frames; hovering a menu option makes that radius sticky until menu close. Whole map still draws no ring. Build 0/0, tests 89/89, localization 0/0.

- L177: Preview final review: whole-map ring removed after the `Cannot draw radius ring of radius 500` error; `MapComponentDraw` is the stable draw path; default ring only while hovering the equipment gizmo. Next pending B6 slice is anchor-aware storage (B6.B6). Build 0/0, tests 89/89, localization 0/0.

- L178: B6.B6 storage research completed: outfit stand direct AddApparel path; shelves/stockpiles via StorageSettings/Accepts/ThingOwner; bookcases excluded unless modded acceptance. Priority/distance/capacity rules must be honored. Initial implementation routes removed clothing to storage without forcing a pre-dress walk; anchor drop is the overflow.

- L179: Odyssey outfit stand API reviewed: direct AddApparel/RemoveApparel, HeldItems, allowRemovingItems, ApparelSourceEnabled/SetAllowHauling, GetFloatMenuOptionToWear/ForceWear, HaulToContainerDuration. Revised B6 order: anchor model/search (C1), deposit (C2), pickup/drop/restore decisions (C3). Automatic transfer validates storage; manual may intentionally use the stand direct path.

- L180: Temporary clothing basket decision: no new entity in first B6 pass. Inventory → anchor/origin storage → unlocked drop near origin; work clothes kept only if required by tags/next WorkType/forced. Existing Wear/transfer jobs are reused to avoid extra haul loops.

- L181: Outfit Stands Plus source inspected. Its return-to-stand job is one stand-targeted job with summed EquipDelay, direct Remove/AddApparel, storage acceptance, locked-apparel checks, and weapon transfer. B6 will mimic the single-job model without depending on the mod; work clothing must be transferred/dropped at session end rather than accumulating in pawn inventory.

- L182: PUAH inspected: no stable public inventory API; it is patch-driven and uses forced-job/reservation/forbidden helpers. B6 will not depend on it or call internals; it will leave normal spawned/stored items and let PUAH haul normally. The temporary basket concept is removed; the anchor is the basket.

- L183: B6.C2 anchor storage implemented: civilian removal now resolves a valid outfit stand/shelf/container/stockpile by storage priority and path; transfer tracker tries inventory, then anchor (AddApparel/ThingOwner/zone), then unlocked drop near anchor. Build 0/0, tests 89/89, localization 0/0.

- L184: Travel ordering generalized: ground clothing, ground primary, and inventory pickup jobs now share one nearest-neighbour path route; inventory wear remains first. Fixed a potential pre-work NRE by validating null storage settings and wrapping civilian-storage lookup. A visual duplicate-icon editor bug is noted for later UI cleanup. Build 0/0, tests 89/89, localization 0/0.

- L185: Inventory default changed to Fixed: resolver defaults and new UI targets use Fixed; `TrimFixedInventory` now trims every inventory entry to its target rather than checking legacy modes. Dynamic overrides no longer bypass trimming. Travel routing now includes ground primary and TakeInventory jobs. Build 0/0, tests 89/89, localization 0/0.

- L186: Emergency correction: removed pre-dress `TrimFixedInventory`; it was dropping excess before clothing jobs and could consume inventory meant for dressing. Fixed trim remains deferred to B6.C3. Kept Fixed target defaults but no pre-dress mutation. Build 0/0, tests 89/89, localization 0/0.

- L187: Fixed drop-loop regression: bulk inventory cleanup stops once and then drops with `interrupt:false`; individual drops still interrupt. Civilian storage now removes a worn piece only when its footprint overlaps a planned cell, so an untagged helmet stays on. Installed source DLL 9518D622. Build 0/0, tests 89/89, localization 0/0.

- L188: Vanilla drop semantics corrected: inventory drops are immediate and no longer call StopCurrentWork; bulk drop also stops once only when needed. This removes the 10-Wear-jobs cascade. Source/installed DLL verified. Build 0/0, tests 89/89, localization 0/0.

- L189: B6 UI staleness fixed: `EquipmentDressTracker.Version` increments on register/unregister/clear; the pawn plan cache invalidates on tracker changes, not only order edits/60 ticks. Added `Wait*` jobs to short activities and blocked B6 restore while drafted to reduce session churn. Source DLL 188DDE4A; install pending/running check. Build 0/0, tests 89/89, localization 0/0.

- L190: Apparel comparison now logs directly to Player.log for glove/scoring diagnosis (current/candidate Def, quality, armor, comfort, result). Build 0/0, tests 89/89, localization 0/0.

- L191: B6 session/UI stability: `Wait*` jobs are short activities, restore is blocked while drafted, and `Pawn_ApparelTracker.Notify_ApparelChanged` bumps the tracker version so the pawn equipment plan cache rebuilds during undress. ApparelCompare logs directly for glove diagnosis. Build 0/0, tests 89/89, localization 0/0.

- L192: Rolled back B6.B2/B3/B5 and anchor-aware civilian transfer after overengineering review. Kept useful patches: non-colonist guards, gizmo preview, immediate drops, travel routing, UI cache refresh, apparel comparison logging, all-worktype pre-work. B6 stands/tables remain design-gated; next is focused inventory release. Build 0/0, tests 89/89, localization 0/0.

- L193: B6 status after rollback: no anchor runtime exists, only API research/design notes. Next minimal work is quick anchor assignment (table/stand/shelf/zone → set/WorkType), with no session/store/restore lifecycle. This borrows the useful Loadout binding idea without reviving overengineering.

- L194: B6 v1 simplified to a storage-assignment gizmo: bind a selected outfit stand/shelf/stockpile to an equipment set; stands expose apparel+primary Defs, general storage exposes all set Defs; no quality/durability/storage-rule overrides, no session/restore. All local set options remain visible.

- L195: B6 v1 UI simplified further: the storage gizmo only opens the saved equipment sets, the player picks one, and it is applied to the selected storage. No per-item editor, no quality/durability override, no storage settings mutation.

- L196: Storage-mod audit: Adaptive Storage Framework, Reel Expanded, Supply Shelf, Haul Master, Neat/Adaptive Primitive/Gravship storage expose Building_Storage/ThingOwner/IThingHolder. One generic stored-apparel scan is sufficient; no mod-specific Defs and no storage quality/durability changes. Current search remains inventory/ground only, so stored apparel is invisible.

- L197: Fixed WornBlocksSelection priority order: higher tag priority now replaces a lower/vanilla same-Def piece; quality only decides at equal tag priority. Added active-set and EquipProbe set/source/priority logs. Build 0/0, tests 89/89, localization 0/0.

- L198: Stored/apparel diagnostics: pre-work no-jobs line now includes inventory target/missing pairs; active-set and selection source/priority logs remain. Confirmed via API that shelves are visible through listerThings, while outfit-stand ThingOwner contents require a dedicated stored-source/extraction path gated by ModsConfig.odysseyActive. Build 0/0, tests 89/89, localization 0/0.

- L199: Added plan diagnostics for activeWorkOverride/config resolution. Pre-work log shows Principal only while autonomy finds WorkType; this must be resolved before mannequin/addable work. Mannequin content remains outside listerThings/Addable scan; stored-source extraction is still pending. Build 0/0, tests 89/89, localization 0/0.

- L200: Pre-work now resolves the WorkType set in the tested log; remaining blocking is `blockedByWorn`. Priority comparison is now logged directly to Player.log for same-Def diagnosis. Inventory targets are visible in the no-jobs line. Build 0/0, tests 89/89, localization 0/0.

- L201: Fixed worn-priority sentinel: unknown/vanilla apparel now returns max rank (lowest priority), not min. Candidate WorkType 3 now correctly wins over vanilla same-cell clothing. Added direct worn-priority and active-set logs. Build 0/0, tests 89/89, localization 0/0.

- L202: WornPriority now recognizes tagged apparel by Def membership in any active set cell; missing footprint/cell mismatch no longer falsely classifies tagged clothes as vanilla. Vanilla-only pieces still get max rank. Direct priority logs should show tagged worn ranks. Build 0/0, tests 89/89, localization 0/0.

- L203: Outfit-stand integration (Odyssey gated): planner searches Building_OutfitStand.HeldItems, creates a targetB Wear job that walks to the stand, removes the apparel into pawn inventory, then reuses the wear flow. Addable scan includes stand HeldItems and direct add handles stand copies. Build 0/0, tests 89/89, localization 0/0.

- L204: Addable dedupes scanned objects by `thing.thingIDNumber` at source and candidate collection, so a Thing visible through both lister and a container is counted once. Closed/generic hidden storage remains a separate scan extension. Build 0/0, tests 89/89, localization 0/0.

- L205: Addable dedupes by thingID and now scans generic Building_Storage/ThingOwner contents (closed shelves/bookcases) as well as outfit stands. Stored copies open via a targetB container wear job. Manual Addable wear uses player-forced semantics so it can replace locked apparel; autonomous paths remain locked-respecting. Build 0/0, tests 89/89, localization 0/0.

- L206: Addable manual path now ignores outfit-stand ApparelSourceEnabled and uses player-forced wear; autonomous planner still respects the switch. Addable also scans generic Building_Storage/ThingOwner and dedupes by thingID. UI camera/input analysis: use KeyBindingDefOf.MapDolly_*/MapZoom_* and KeyPrefs, never hardcode WASD; do not add map-camera code until window absorption is tested. Build 0/0, tests 89/89, localization 0/0.

- L207: Addable stored detection now treats direct Building/ThingOwner parents as stored and manual apparel equip accepts either holder form. Deduplication remains by thingID; manual Addable uses playerForced. Build 0/0, tests 89/89, localization 0/0.

- L208: Keybinding audit complete: camera/time hotkeys use KeyBindingDefOf.MapDolly_*/TimeSpeed_*/TogglePause; queue uses QueueOrder; quantity/additive modifiers use ModifierIncrement_10x/100x; search cancel uses KeyBindingDefOf.Cancel. No hardcoded WASD/digits/Shift-Ctrl modifier keys remain in UI paths. Build 0/0, tests 89/89, localization 0/0. Source E6503FF9; install pending while game is running.

- L209: Addable now scans every Building implementing IThingHolder (Building_Bookcase included, not only Building_Storage/OutfitStand). Contents are deduped by thingID; manual stored copy uses the generic container wear path. Build 0/0, tests 89/89, localization 0/0.

- L210: Addable book identity now includes Book.Title so differently titled books do not collapse into one row; style/graphic already distinguishes appearance-only variants. UI key audit complete: no hardcoded KeyCode/WASD/shift/control paths outside UiKeyBindings. Build 0/0, tests 89/89, localization 0/0.

- L211: Addable tooltip enrichment: book title/detailed description/inspect string; apparel armor sharp/blunt/heat and comfort; ranged weapon DPS/accuracy/AP/range; melee DPS. Book identity includes title. Build 0/0, tests 89/89, localization 0/0.

- L212: Fixed invalid Book→Apparel cast path by skipping the optional vanilla apparel optimizer when a carried Book exists and catching optimizer exceptions. Addable stored take now uses TakeFromContainer; generic bookcase contents are extracted through a targetB container job. Book tooltip duplication reduced. Build 0/0, tests 89/89, localization 0/0.

- L213: Wear/replace policy defined: personal clothing inventory-first; work clothing may stay at the source outfit stand only when safe, otherwise inventory; anchor/stockpile before ground; no personal/forced items on mannequins. Current extract-to-inventory then Wear path intentionally kept.

- L214: Addable performance fix: availability is computed once per scan, not twice per frame with pathfinding; scan batch reduced to 32 and cache extended to 300 ticks; tooltip details are lazy/visible-row only; book identity includes title. Build 0/0, tests 89/89, localization 0/0.

- L215: Wear-from-stand now removes conflicting old apparel before inserting the target into inventory, so the target no longer consumes the slot and forces the old piece to the ground. Vanilla optimizer is skipped whenever non-Apparel inventory exists, eliminating Book/Corpse cast errors. Build 0/0, tests 89/89, localization 0/0.

- L216: Addable/TakeInventory reject Corpse/Pawn/Building and require `CanAcceptAnyOf`; this prevents the Compositable Loadouts Corpse→Apparel crash path from being fed by our inventory actions. The vanilla optimizer is guarded against any non-Apparel inventory. Build 0/0, tests 89/89, localization 0/0.

- L217: Mannequin wear order corrected: MakeRoomForTarget only runs when the inventory cannot accept the new target; otherwise the normal Wear/TryUnequip delay removes the old piece. This restores helmet equip/unequip timing and avoids instant ground drops. Build 0/0, tests 89/89, localization 0/0.

- L218: Addable cache flicker fixed: partial scans no longer replace the last completed candidate list; the list refreshes atomically when scanning finishes. Vanilla optimizer catch no longer logs. Build 0/0, tests 89/89, localization 0/0.

- L219: Addable inventory quantity dialog added: slider/1..max based on the selected card stack count, not the candidate total; confirm calls TakeInventoryNow with the exact amount. Mannequin target now tries direct inventory insertion first (ignoring weight/capacity until failure) before making room; future direct stand use remains planned. Build 0/0, tests 89/89, localization 0/0.

- L220: Reference checkpoint tagged `v0.3.0-alpha.100-b6-refactor-base` at `0b2b7fa`. Health baseline: optimizer guard, vanilla quantity slider, tests and localization passing. B9 code-health split starts from this tag; behavior must remain unchanged.

## B9. Code-health split — Addable first

Goal: reduce the 510-line Addable partial into owned modules before adding the manual primary lock. Every B9 batch is behavior-preserving and must end with build, tests and localization verification.

- B9.1 State/model: move addable fields, `AddableMode`, `AddableCandidate` and mode toggles to `Dialog_WorkControlDetails.Equipment.Pawn.Addable.State.cs`.
- B9.2 Scanner: move availability, candidate cache, batched scan, identity and rank to `...Addable.Scanner.cs`.
- B9.3 View: move `DrawAddable`, addable context label and addable tooltip to `...Addable.View.cs`.
- B9.4 Actions: move direct equip/take, quantity completion, feedback and float menu to `...Addable.Actions.cs`; remove the original mixed file.
- B9.5 Wear/container review: only after B9.1-B9.4 are stable, inspect `JobDriver_WearFromInventory` and `JobDriver_TakeFromContainer` for extraction seams. No behavior change in the first pass.
- B9.6 Manual primary lock: resume functional work after B9.1-B9.5 and B9 verification.

Rules:
- No method body changes while moving; only namespaces/usings and partial-file ownership.
- No functional changes, no localization changes and no new cache semantics in B9.
- Verify after each batch; if any behavior or test changes, revert that batch before continuing.

- L221: B9.1-B9.4 Addable split completed with behavior-preserving moves: state/model `c0a3ec0`, scanner `0e5d4b9`, view `b283854`, actions `aa3b869`. Build 0/0, tests pass, localization 0/0. B9 reference remains `v0.3.0-alpha.100-b6-refactor-base`. Next: B9.5 Wear/container seam review, then manual primary lock.

- L222: B9.5 Wear/container review completed at 6cd7711: outfit-stand extraction plus make-room moved to JobDriver_WearFromInventory.Container.cs; JobDriver_TakeFromContainer stays cohesive (65 lines) because its ThingOwner/count semantics are not shared enough to justify a new service. Removed a duplicate using in the equip driver. No behavior change. Design-pattern rule for B9+: add an abstraction only with a second real caller or a policy that must stay consistent; existing EquipmentTransferService, EquipmentJobFactory and planner/service composition remain the preferred seams.

- L223: B9.6 manual primary lock implemented at `b5adb3a` behind `lockManualPrimary` (off by default). Shared `PrimaryEquipmentPolicy` now owns lock read/write for planner, weapon UI and manual equip. Addable and inventory equip pass `lockAfterEquip:true`; direct vanilla player Equip jobs are caught by the forced-job Harmony postfix. Autonomous, Equip now and gizmo do not create locks. Successful manual primary equip shows a localized lock message. Build 0/0, tests pass, localization 0/0. Pending runtime verification.

- L224: Manual inventory equip regression investigated from Player.log: `StopCurrentWork` was ending the current job with `startNewJob` defaulting true, so the interrupted work job started a think-tree replacement and pre-work before the manual action. Fixed at `8369298` with `startNewJob:false`; added an EquipWeapon start diagnostic. Build 0/0, tests pass, localization 0/0. Pending runtime verification.

- L225: Manual primary lock extended at `5774fe0`: inventory equip passes `lockAfterEquip:true`, and direct vanilla player Equip jobs are locked by a Harmony postfix on `Pawn_JobTracker.StartJob` using `playerForced` so autonomous Equip now/gizmo jobs remain unlocked. Addable now uses the shared message helper. Build 0/0, tests pass, localization 0/0. Runtime verification pending; setting is read live but the game must load the current DLL.

- L226: Fixed Equip now/gizmo WorkType regression: capture ActiveWorkService before interrupting, pass it to BuildDressJobs, and store it on the runtime-only PawnWorkOrder field for queued intents. Primary planner now treats an off-set locked Def as authoritative: returns when it is current and tries to restore it otherwise. Inventory equip locks before starting and reasserts on FinishEquip. Added temporary manual-lock diagnostics. Build 0/0, tests pass, localization 0/0. Pending runtime verification with Simple Sidearms.

- L227: Fixed reentrant NRE from `JobDriver_EquipFromInventory.Notify_Starting`: it called `EndJobWith` while `StartJob` was still assembling the job. Pre-toil reservations now return false when the weapon is unavailable, and Notify_Starting only initializes duration. Manual inventory jobs set `playerForced` so FinishEquip reasserts the lock only for manual actions; autonomous equip jobs no longer write locks. Build 0/0, tests pass, localization 0/0. Pending runtime verification.

- L228: Inventory equip no longer locks before the job starts; FinishEquip sets the lock and shows the message after the weapon is actually equipped. The primary planner now treats a lock with a different current primary as a stop signal (external sidearm/weapon system owns the slot) and only restores the locked Def when the pawn has no primary. This removes the double-change/return cycle while preserving no-primary recovery. Build 0/0, tests pass, localization 0/0. Pending runtime test with Simple Sidearms and the NRE repro.

- L229: Added temporary `[EquipTrace]` postfix on `Pawn_EquipmentTracker.AddEquipment` to identify external primary changes while a manual lock exists. Latest log confirms WorkType pre-work runs but returns `no jobs` because the worn pieces win `blockedByWorn`; no second OrderedWork equip appears after inventory lock. Build 0/0, tests pass, localization 0/0.

- L230: Fixed the trace patch: Harmony binds by parameter name and `AddEquipment(ThingWithComps newEq)` rejected `added`, aborting `PatchAll`. That removed the gizmo and optimizer/finalizer patches, which is why the Book cast returned. Renamed to `newEq`; full verification passes. Pre-work behavior remains `blockedByWorn` for same-Def better worn copies, not a trigger failure.

- L231: EquipTrace confirms the double switch is Simple Sidearms: `JobGiver_QuicklySwitchWeapons` calls `equipSpecificWeapon(..., dropCurrent:true)` after the Bow lock. Added optional `SimpleSidearmsLockPatch` that suppresses only the automatic Quick Switch giver while a manual primary lock exists; manual sidearm commands remain available. No hard dependency: Prepare skips the patch when the type/method is absent. Build 0/0, tests pass, localization 0/0. Pending runtime verification.

- L232: B10 minimal Addable scan: replaced the full-map `AllThings` loop with `Map.listerBuildings.allBuildingsColonist` plus `IThingHolder`; ground remains from `listerThings.ThingsInGroup`, dynamic cell filtering/cache unchanged. B2.6 Worn view added as a Cells/Worn toggle; worn rows show apparel, click selects occupied cells for Addable CellFilter, right-click exposes lock/remove/info. No pawn/corpse/shuttle source expansion. Build 0/0, tests pass, localization 0/0.

- L233: UI follow-up: Cells/Worn is one toggle whose label shows the current mode; layer button width reduced 10% to 171 and anchored inside the panel; responsive widths hide the layer/actions when the panel is too narrow. Inventory header now clamps Actual/More and ellipsizes the title instead of collapsing into buttons. Addable stores are limited to Building_Storage, Building_OutfitStand and Building_Bookcase. Build 0/0, tests pass, localization 0/0.

- L234: Ellipsis pass: Addable title/context, job strip and gear summary now use LabelEllipses with full-text tooltips where useful; responsive width calculations clamp to the panel. Future backlog: Weapons/equippables needs its own Primary search/equip button, same pattern as inventory/Apparel; Worn multi-cell selection remains an OR with existing def/thing dedupe. Build 0/0, tests pass, localization 0/0.

- L235: Added `UiButtonBar.ButtonEllipsis`: buttons truncate to `...` with full text in the tooltip. Applied to sets Equip now/Overrides/Open editor, inventory Actual/More, Required header and Cells mode/layer controls. Inventory More now shows `More`/`Más` when space allows and compresses to `...`. Addable cell-filter context text is yellow. Worn selection remains non-sticky because the apparel may be replaced; only Addable filter highlighting was added. Build 0/0, tests pass, localization 0/0.

- L236: Cells header uses 20/60/20 mode/layer/actions, with 56px mode minimum, 24px More minimum, and hides controls below usable width; layer selector fills available width. Inventory hide threshold accounts for the full More button, preventing overlap. Addable title remains ellipsized and cell-filter context is yellow. Build 0/0, tests pass, localization 0/0.

- L237: B7.1/B7.2 first slice: private `InventoryCellKind` model and actual-inventory `P`/`C` badges. Equipped primary gets a synthetic one-copy row and routes to `OpenPrimaryMenu`; carried items get `C` while keeping the existing float for now. Drop-all/more operate on stock rows only. No require P/G marker or carry-specific float yet. Build 0/0, tests pass, localization 0/0.

- L238: Direct Equip repair and B7.3: vanilla ground Equip jobs are treated as manual unless marked `count=-1` by the autonomous planner; StartJob stores the old primary and applies the lock. Added the carry-specific float: move to inventory (then normal inventory actions), info and drop; Pawn/Corpse cannot be stored. Build 0/0, tests pass, localization 0/0.

- L239: Direct Equip lock moved from StartJob to `JobDriver_Equip.Notify_Starting`, which runs reliably for vanilla/Simple Sidearms ground equips. It stores old primary and locks unless autonomous jobs are marked `count=-1`. Carry float now mirrors inventory Drop 1 / Drop X / Drop all and hides move-to-inventory for Pawn/Corpse. Build 0/0, tests pass, localization 0/0. Runtime verification pending.

- L240: Ground-equip hook changed to a `JobDriver_Equip.Notify_Starting` prefix and autonomous marker changed to `-9999`, avoiding collision with unrelated job counts. Stored primary equipment (outfit stand/building) now queues TakeFromContainer then EquipFromInventory, so Addable can equip it. Build 0/0, tests pass, localization 0/0.

- L241: Added a second StartJob prefix for `JobDefOf.Equip` as a fallback: it stores the old primary and locks before the driver starts, skipping only the `-9999` autonomous marker. This covers direct vanilla/Simple Sidearms ground equips even if the driver hook is bypassed. Stored Addable primaries use TakeFromContainer + EquipFromInventory. Build 0/0, tests pass, localization 0/0. Runtime verification pending.

- L242: Building-held primary detection fixed: `Thing.ParentHolder` for outfit stands/storage is the building Thing, not necessarily a ThingOwner. `EquipPrimaryNow` now resolves either shape and routes to TakeFromContainer + EquipFromInventory. Build 0/0, tests pass, localization 0/0. Pending runtime test from Addable/mannequin.

- L243: Addable source affordance: candidate tracks its building container, renders the container icon and includes “Stored in” in the tooltip; the row float adds “Search item”, which now jumps the camera to the container/thing and selects it without issuing a pawn job. Build 0/0, tests pass, localization 0/0.

- L244: B7.4 minimal complete: required inventory gives an active tag/override primary a synthetic target 1, counts the equipped primary, and shows G only when the resulting target is 0. Positive targets have no badge; removing the primary source removes the row. Editor alternatives and Dynamic removal remain. Build 0/0, tests pass, localization 0/0.

- L245: B7.6 complete: runtime InventoryRetentionMode is always Fixed; Dynamic remains only as a legacy enum/save value and is normalized on load. Directory/mapper/resolver/UI all force Fixed, Dynamic localization/UI was removed, and the resolver test covers legacy Dynamic normalization. B7.5 closed as unnecessary after confirming inventory cleanup never sees equipped primary. Build 0/0, tests pass, localization 0/0.

- L246: Primary demand model corrected after user testing: every active tag's first primary is a real InventoryEntries target; duplicate tags sum. Manual/forced primaries outside all tags get no natural target (G only) until the player overrides. AddInventoryJobs skips a primary target of 1 because the primary planner equips it, but target 2+ still collects an extra copy. Added tests for forced tagged/untagged and duplicate tags. Build 0/0, tests pass, localization 0/0.

- L247: Current Player.log showed a reentrant NRE from `JobDriver_WearFromInventory.Notify_Starting` calling EndJobWith during StartJob. Pre-toil reservations now validate `IsTargetAvailable` and Notify_Starting only returns, matching the EquipFromInventory fix. Build 0/0, tests pass, localization 0/0.

- L248: B6 design consolidated and documented. Approved method 1 automatic two-radius search (work anchor + nearest storage + dressing radius), method 2 optional explicit storage/zone anchor, vanilla-state-only danger gates, civil clothing inventory -> storage -> ground, work clothing storage-if-accepted else pawn-cell ground, path-cost nearest selection, no new building, no custom hazard detection, and map-global anchor settings with destruction loss accepted. Storage audit: Building_Storage (slot group/IStoreSettingsParent), Building_Bookcase (IThingHolder/IStoreSettingsParent), Building_OutfitStand (IThingHolder/IStoreSettingsParent); Zone_Storage is a Zone, not a Thing; explicit zone anchoring is approved for B6.2 via zone identity and StorageSettings, while method 1 continues to see its items as ground. Build 0/0, tests pass, localization 0/0.

- L249: B8.1: right-click pawn row opens Copy/Paste of the session-only WorkType priority order. Paste filters out WorkTypes the target cannot perform; no schedule, zone, giver override or profile data is copied. Fixed max-column and responsive labels remain unchanged. Build 0/0, tests pass, localization 0/0.

- L250: B8.2: shared session `WorkClipboard` now stores WorkTypes and per-WorkType giver orders. Work Control still copies only WorkTypes; the pawn Work panel clipboard menu copies/pastes WorkTypes, givers, or both independently. Giver paste filters valid givers and applies only to compatible WorkTypes present on the target; schedules/zones/equipment remain untouched. Build 0/0, tests pass, localization 0/0.

- L251: B8.2 follow-up: Clipboard button widened to 82px and still ellipsizes. Giver paste now validates against the target effective giver order instead of only the def workType, preserving mod/runtime givers when copying to self. Build 0/0, tests pass, localization 0/0.

- L252: B8.2 follow-up: Clipboard button widened to 92px. Giver paste resets the WorkType override when the pasted order equals the global order, and `HasAnyOverride` ignores no-op overrides so Reset all is not enabled without a real difference. Build 0/0, tests pass, localization 0/0.

- L253: B8 closed with Work Control multi-pawn two-level clipboard: WorkTypes, givers or both; paste follows the current 2+ selection when the clicked pawn is selected, otherwise the clicked pawn. Messages name source and destination. Work panel remains the independent two-level editor. Optional future: merge-vs-replace WorkTypes and UI-level tests.

- L254: Work Control selection: a second plain click deselects; Shift remains the multi-select modifier. Palette chips widened to 170px and show passion icon+level, current order position and capability for a single selected pawn; multiple selected pawns show neutral/no per-pawn info. Drag/drop behavior unchanged. Build 0/0, tests pass, localization 0/0.

- L255: Multi-select input corrected: `UiKeyBindings.SelectMultiple` uses the actual Shift key (`Event.current.shift`) instead of `ModifierIncrement_10x` (Ctrl in current KeyPrefs). Quantity steps keep their existing bindings. Build 0/0, tests pass, localization 0/0.

- L256: Salud 1: equipment pre-work/apparel/plan/drag logs gated to the existing log categories; temporary EquipStart, ManualEquip, PrimaryLock and EquipTrace diagnostics removed. No behavior changes. Build 0/0, tests pass, localization 0/0.

- L257: Salud 2: quantity modifiers renamed Increment10x/Increment100x; real Shift (`SelectMultiple`) is used for pawn/cell multi-select. Work panel Reset all compares loaded giver drafts against baselines instead of recalculating global orders during draw; unused WorkGiverOrderService.HasAnyOverride removed. Build 0/0, tests pass, localization 0/0.

- L258: Salud 3: split `WorkControlRows` into `WorkControlRows.cs` (core/lane cache), `WorkControlRows.Render.cs` (pawn column, lane cards, drag card and tooltips) and `WorkControlRows.Clipboard.cs` (copy/paste menu and actions). Behavior unchanged. Build 0/0, tests pass, localization 0/0.

- L259: Salud 4a: split `EquipmentResolver` into core (`Resolve`, ordered sets/role helpers), `EquipmentResolver.Sets.cs` (apply sets, rule/cell resolution, mandatory coverage) and `EquipmentResolver.Overrides.cs` (forced overrides, inventory/primary resolution, inventory entries). Behavior unchanged; full tests pass. Build 0/0, localization 0/0.

- L260: Salud 4b: split `EquipmentExecutionService` into core (`BuildDressJobs`, `CanExecute`), `.Equip.cs`, `.Inventory.cs` and `.Wear.cs`; same facade/signatures and behavior. Full tests pass. Build 0/0, localization 0/0.

- L261: Salud 4c: split `Dialog_EquipmentEditor.Added` into core, `.Global.cs`, `.Local.cs` and `.Drag.cs`; the five drag states remain in core and method call order is unchanged. Full tests pass. Build 0/0, localization 0/0.

- L262: Weapons & equipables now has an Equip primary search button. It calls EquipNow with primaryOnly=true: plan still respects forced primary, but only primary jobs are built/ordered. Queued primary-only intents carry a runtime flag so BuildCurrentEquipmentJobs does not expand to apparel/inventory. Build 0/0, tests pass, localization 0/0.

- L263: Primary button label is now Primary/Primaria and width-clamped to the panel. Removed the legacy Dynamic retention mode entirely: enum, PawnEquipmentOverride.mode serialization, EquipmentOverrides.InventoryModes, Plan/EffectivePlan dictionaries, UI mode params and tests. Old save mode nodes are ignored. Build 0/0, tests pass, localization 0/0.

- L264: Primary module title renamed Primary hand / Mano primaria; primary search button renamed Equip / Equipar. Button remains width-clamped and primary-only. Build 0/0, tests pass, localization 0/0.

- L265: B6.1 implemented: EquipmentSearchOrigin captures newJob targetA/B with station InteractionCell priority (animal spot targetB included), picks nearest player storage by path cost inside the work radius, and uses a second dressing radius for apparel/storage search. Pre-work passes the new job; no gizmo/post-work yet. New setting `equipmentDressingRadius` exposed in General config. Build 0/0, tests pass, localization 0/0.

- L266: B6.1 debug overlay added: `equipmentDebugSearchAreas` in General config draws green work and dressing radii for pawns with a stored runtime anchor. Also guarded HiddenWorkTypeService/Patches against `Pawn_WorkSettings` before initialization, fixing the debug-spawn Kelly error. Build 0/0, tests pass, localization 0/0.

- L267: Debug overlay narrowed to selected pawns only. Latest Player.log rows came from the previously installed DLL because the new one was locked; RowDrag logs are already gated in source. HiddenWorkType init guard remains pending install. Build 0/0, tests pass, localization 0/0.

- L268: Future Work Control QoL: when a WorkType filter is active, offer sorting pawns by competency for that WorkType (best first), independent of current lane position. Not implemented; backlog after B6.

- L269: Weapon penetration preview fixed: `WeaponComparer.Penetration` now reads actual projectile AP with a Thing; editor preview clamps unset melee tool AP (-1) to 0. Addable no longer shows multiplier/`-100%`. Build 0/0, tests pass, localization 0/0.

- L270: Weapon AP follow-up: projectile detection now accepts any verb with a default projectile (not only `verb.Ranged`), covering short bows and modded verbs. Melee preview AP clamps -1 to 0. Build 0/0, tests pass, localization 0/0.

- L272: AP fallback: if projectile AP returns 0, the preview uses damage*0.015 and the instance path also falls back to null-weapon/base AP. This should cover short-bow/modded projectile defs that report 0 through the normal stat path. Build 0/0, tests pass, localization 0/0.

- L273: B6.1.1/B6.2 re-scoped after review: automatic B6.1.1 is a single local radius around the pawn/current origin with no storage-content scan; explicit B6.2 anchors are checked by WorkType and radius/path, not by item content. This avoids the 32+32 double-area/64 reach confusion and keeps per-pre-work cost to local item filtering plus a small anchor list.

- L274: B6.1.1 implemented: `EquipmentSearchOrigin` now holds one pawn-centered radius; second dressing radius/setting removed; debug is one selected-pawn ring. Weapon tooltips now label ranged AP as Blindaje and CaC tool AP separately, and include projectile/tool damage type/capacities. Build 0/0, tests pass, localization 0/0.

- L275: B6.1.1 center corrected to the new job target/building InteractionCell (or pawn for moving/no-target jobs) while keeping one radius. CaC AP now uses vanilla fallback `tool.power * 0.015` when `tool.armorPenetration` is unset (-1), matching the 13% short-bow tooltip. Build 0/0, tests pass, localization 0/0.

- L276: Weapon detail follow-up: ranged tooltip now uses real range (base range × range multiplier), warmup with decimals, and weapon cooldown stat; CaC AP uses the vanilla `-1` damage fallback. Labels split Blindaje/CaC and show projectile damage type/tool capacities. Build 0/0, tests pass, localization 0/0.

- L277: Equipment editor camera now uses shared `UiCameraControls` for map pan and MapZoom keys; Work Control uses the same helper. Addable tooltip now lists T/S/M/L accuracy bands. Build 0/0, tests pass, localization 0/0.

- L278: Camera follow-up: `UiCameraControls` consumes only one window per frame, supports mouse-wheel zoom outside scroll views, and is used by both editor and pawn panel. Accuracy tooltip now reads `AccuracyTouch/Short/Medium/Long` stats instead of verb defaults. Build 0/0, tests pass, localization 0/0.

- L279: Metadata readability: draw metadata values in a shared computed column with two spaces after the label colon, instead of a per-line jagged value start. Build 0/0, tests pass, localization 0/0.

- L280: Camera polish: pan speed restored to base; mouse-wheel zoom attempt removed entirely because it did not reach the map. One-frame guard remains to prevent double movement. Build 0/0, tests pass, localization 0/0.

- L281: B6.2.1 started: `DressingAnchorSettings` persisted in the game component; player storage buildings can be toggled as anchors via a gizmo; pre-work chooses the nearest compatible anchor for the active WorkType (empty filter means all). Current limitation: no anchor WorkType editor, no zones, no post-work pending/deposit yet. Build 0/0, tests pass, localization 0/0.

- L282: B6.2.2: replaced the global `equipmentSearchAreaEnabled` with `equipmentIdleWholeMap` (migrated and versioned). `InSearchArea` now only honors explicit whole-map/idle context; pre-work and anchors always search local pawn/target centers. Added two-center SearchOrigin (pawn + work target) and debug draws both. Build 0/0, tests pass, localization 0/0.

- L271: Clothing module `+` picker can create and assign a new set in one flow. Name base is `pawn.LabelShort-RoleLabel`, suffixed with `-2`, `-3` until unique; save failure keeps the picker open. Build 0/0, tests pass, localization 0/0.

- L283: B6.2.3 anchor lifecycle and area: `DressingAnchorSettings` now stores `mapUniqueId`; old anchors are bound once on load when a single live eligible building matches, stale map anchors are pruned, and nearest-anchor lookup is map-scoped. Search areas now follow `Building_OrbitalTradeBeacon`: passable region traversal from each center, door regions excluded, cells limited by the configured radius; open rooms/outdoors work and walls stop the search. Added `Alert_DressingAnchorOverlap`, a persistent opt-out alert listing both competing anchors and their WorkTypes, with culprit jump targets. Build 0/0, tests 91/91, localization 0/0. Installed `5B49A8BA5F7F6F7DD99617CF2A8F40DB8B3E722CB99318D4CC46A37F6898C527`.

- L284: Anchor overlap alert now requires same passable region, so adjacent/enclosed rooms do not warn. Added anchor-area field-edge drawing using the same wall-aware cells; no debug setting is required. Dressing-anchor gizmo is now a toggle with active/inactive label, radius, WorkTypes, area model and overlap names in its description. Build 0/0, tests 91/91, localization 0/0.
- L285: Anchor area drawing is now selection-only to reduce visual noise: unselected anchors draw nothing; selected normal anchors use bright green; selected conflicting anchors use orange. Build 0/0, tests 91/91, localization 0/0. Installed `7C4909546FE9A6C30811FB95717B4A1F451EF62EEA37F9426DDD485B56575979`.

- L286: Reduced the default global search radius from 30 to 16. Added per-anchor radius storage and right-click menu on an active anchor gizmo: use default or 8/12/16/20/24/30/40. The per-anchor radius drives the anchor search origin, overlay and gizmo description; explicit Equip-now overrides still win. Build 0/0, tests 91/91, localization 0/0. Installed `38C8F1A6FAA86D8E132BCD07E38246DA61F4BD66A97A1DD50B7C9EF3A3EA1E02`.

- L287: Replaced fixed anchor-radius options with a 5–80 `Dialog_Slider`; right-click also lists active anchors and offers `Next active anchor` with wraparound. Added `equipmentAnchorSearchCount` (default 3, range 1–10). `FindBest` ranks anchors by path cost (2.5), work-target proximity (2.0), and distinct stored apparel defs (1.5), then the top N contribute wall-aware areas to one search origin. No hard anchor-count limit. Build 0/0, tests 91/91, localization 0/0. Installed `15EA93752F2647FC19E122CC73251CB62F191AA04366D228459FA52D386B64BA`.

- L288: Replaced the invasive per-anchor `Go to` list with a searchable anchor panel using label, storage group, WorkTypes and position. Radius editing now opens a live 5–80 slider dialog so the selected area updates while dragging. Overlap warnings now require same region and intersecting effective radii. Debug search rings use the actual top-N centers. Added a searchable per-anchor WorkTypes checklist; empty remains all WorkTypes. Build 0/0, tests 91/91, localization 0/0. Installed `8237F6F5C71DECC48CBBE39102A382D846145FCB7F6A202825126E57F625E8B5`.

- L289: Merged anchor radius and WorkTypes into one non-pausing configuration dialog opened on activation; draft preview, Accept/Default/Cancel, drag-painted WorkTypes and empty-selection rejection message. Anchor search rows now show live building icons, tooltips, borders and group info without coordinates. Added an optional Simple Sidearms API bridge: non-tool primaries defer when enabled, tools still use Ordered Work primary, and explicit Sidearms intent wins. Build 0/0, tests 91/91, localization 0/0. Installed `5016BEEF74CC7448699662039FA5315AE49DCF127E2A1C4F465C6941502D1A8B`.

- L290: Removed the lower Cancel button from the combined anchor dialog; X/Esc cancels. Simple Sidearms bridge now yields **all** primary weapon/tool hand choice to Sidearms when enabled, keeping only the requirement; without Sidearms the old tag/tool primary path runs. Anchor ranking now requires route relevance within the anchor radius before scoring, so far off-route anchors are not selected or debug-drawn just to fill the top-N count. Build 0/0, tests 91/91, localization 0/0. Installed `6087C5122B20714B684195ACD0B2B468887333751D3D29F789B08F99F638302F`.

- L291: Anchor route filter now follows the actual pawn path (PawnPath nodes) with the anchor radius as corridor, falling back to the straight segment only when no path exists. Without Sidearms, primary work now checks inventory tools first and equips the first positive relevant-stat offset before tag fallback. Fixed `SimpleSidearmsLockPatch` to yield the hand when the compatibility setting is on, removing the remaining lock/switch conflict. Build 0/0, tests 91/91, localization 0/0. Installed `E9275AE3F4E35F3F58E4C459E5758DB1920FE7FC7E93CA2E3EDAF8B0D924518E`.

- L292: Route relevance now checks the anchor's wall-aware area against actual path nodes, so sealed-room anchors no longer qualify just because their center is near. Work tools keep a qualifying tool already in hand to avoid tag/tool churn, otherwise pick the highest relevant stat score from inventory; forced primary still wins. Fixed the Sidearms lock Harmony patch so it yields when Sidearms owns the hand. Build 0/0, tests 91/91, localization 0/0. Installed `DF2F574DFC64B94A445DC84F5FB27C80331B5523A3FC5E518AD043C3B06B3CCD`.

- L293: Corrected route semantics: path nodes form a corridor toward each anchor; reachability/pathfinding decides doors/walls. Work tools now win before forced/mandatory/tag during active work, compare current hand against inventory for a better relevant-stat score, include yield stats, and keep the current tool on ties to avoid churn; forced resumes when work ends. Build 0/0, tests 91/91, localization 0/0. Installed `935D2902C1303534F9B0C1EFC7E5BFEC211BC3459ADC097A1E3EFB2D8118011B`.

- L294: Added `Equipment / anchors` diagnostics: candidate work-type/reach/route distance/score/accepted, selected anchor list, work-tool stat/score/keep/equip decisions, and autonomy skip reasons. Autonomy now skips while a work job is active, which should stop the idle/tag primary from replacing a work tool between individual jobs. Route logging also distinguishes missing path from zero distance. Build 0/0, tests 91/91, localization 0/0. Installed `97A5F278B92C46140030DDC09DB14AE777A7C8515ED72425F6225A6CAAF541CC`; this includes the work-queued autonomy guard.

- L295: Reused `StatIndex.GetFor` (the Work Control dynamic skill-metadata index) for work-tool stat scoring, replacing the fixed WorkType switch. Added actual carried-inventory to `[WorkTool]`, and `[InventoryPlan]` target/current/remaining/candidate logging. Build 0/0, tests 91/91, localization 0/0. Installed `77701CC43E1ACE81C251705E73E10192B4248AC52F2AF756C490F0960F9B9423`.

- L296: Tool stat scoring now uses `StatIndex.GetFor` dynamically; logs confirm ConstructionSpeed, MiningSpeed/Yield, cooking and butchery stats. Added job-level split: `DoBillsCook` drops `Butcher*`/`Meat*` stats, `DoBillsButcher*` keeps them. `[WorkTool]` logs `butcherJob` and actual carried inventory; `[InventoryPlan]` logs target/current/remaining/candidates. Build 0/0, tests 91/91, localization 0/0. Installed `C77A42BD7BDE9FCCD03AD63601CD6133EECAB87BB30BD0F6E9C6B226E674BB60`.

- L297: Route corridor now uses exactly the effective anchor radius (no hidden 12-cell floor). Added opt-in `Allow melee/unarmed hunting` via a `WorkGiver_HunterHunt.ShouldSkip` postfix: when enabled and a Hunt designation exists, a pawn without a ranged weapon can start the hunt so pre-work can equip the WorkType hunting weapon. Default remains vanilla. Build 0/0, tests 91/91, localization 0/0. Installed `88A19B874301F8AAC11DAB6D020265C8F596B0B6814AE8F7DF448C8BC6F674B5`.

- L298: Pre-work now accepts `fromQueue` work jobs and inserts equipment jobs before the queued work job, so the first work tick has the planned tool/weapon. Anchor candidate selection now filters anchor centers by the pawn's current search/vision radius (unless whole-map is explicit), then ranks visible anchors; anchor radius remains the search-area size. Render remains discarded. Build 0/0, tests 91/91, localization 0/0. Installed `F32E1235FFA907316D676A332F03FCB837111EEB7948C17138CC8E9D81E00CCF`.

- L299: Added `equipmentAnchorSearchMarginPercent` (0–100%) expanding only the anchor candidate range from 16 to 32; pawn and anchor areas remain unchanged. Hunting promotes the WorkType set primary ranged alternative and falls back to a ranged weapon in actual inventory, with `[HuntWeapon]` logging. Anchor selection still uses pawn-centered vision and top-N weights. Build 0/0, tests 91/91, localization 0/0. Installed `DC4420462BCD103C4B533FCF1EC1655119D98C08780CEA887C6DFB27E40C4301`.

- L300: Anchor search margin now measures pawn-to-anchor distance with `PawnPath.NodesReversed.Count` (actual path) instead of Euclidean distance. Hunting primary promotion remains WorkType-first with inventory ranged fallback. Build 0/0, tests 91/91, localization 0/0. Installed `2C5B41AD6F46F8418C1B3D1EE48F362AB1E0C4C1EF5C71785C6D8809E8FBBFCB`.

- L301: Confirmed anchor margin, hunting ranged weapon selection, and queued-work equipment timing in game. Confirmed Simple Sidearms can operate independently. Documentation/checklist updated. Code-health audit: build 0 warnings, tests 91/91; removed dead `FindNearest`; remaining intentional hotspots are `DressingAnchorService` search/scoring and `EquipmentPrimaryPlanner` tool/hunt/force orchestration. Next implementation order is post-work/PendingWorkRestore, then inventory cleanup (Ordered Work + PUAH), then B11 inventory/require editor.

- L302: Anchors now participate only in WorkType dressing/undressing. Casual/other set dressing skips anchor selection and uses the pawn-local search radius, or whole map when `Search whole map outside work` is enabled. Missing Defs from unloaded mods remain name-only in saves; runtime lookup uses `GetNamedSilentFail`, so missing items are skipped and resolve again when the Def returns. Build 0/0, tests 91/91, localization 0/0. Installed `03E62BBECF793319D82C75E027243AF8CC8F4F225ECD8EC5010D0BD65FDDBE30`.

- L303: Investigated post-work and cleanup against the current services and PUAH Continued. Added `docs/explanation/post-work-cleanup-plan.md`: persisted pending session per pawn/worktype/map, sleep/eat grace rules, restore order, fixed inventory trim at session end, missing-def behavior, and PUAH boundary (no internal API calls; leave spawned/stored items). Next implementation order remains PendingWorkRestore, cleanup, then B11. Documentation refreshed; no post-work code yet.

- L304: Implemented inventory cleanup for Equip Now and autonomous Equip Now. `InventoryCleanupService` keeps required plan entries/selections/primary alternatives, auto-detects PUAH via reflection (`CompHauledToInventory.RegisterHauledItem` + `PawnUnloadChecker.CheckIfPawnShouldUnloadInventory`), or creates one grouped `OrderedWork_CleanInventory` job per destination. WorkType-sourced items go to the nearest compatible anchor; other items drop at the pawn. Cleanup skips working, drafted, downed, mental, forced and queued-work states. Build 0/0, tests 91/91, localization 0/0. Installed `BE076D30D371E7075C7A7D47ED1063760F3689AAFDECAA5A23593BCF1D173F1D`.

- L305: Cleanup now runs after dress jobs; PUAH marking is separate from queueing, so its unload request is queued only after equipment jobs. WorkType items go to the nearest compatible anchor and are kept when none exists; non-WorkType items use a release anchor (`allowCleanupDrop`, exposed in the combined anchor dialog) or nearest accepting storage before ground. Added grouped `OrderedWork_CleanInventory` destinations and reduced per-anchor logs to debug-search-area mode. Build 0/0, tests 91/91, localization 0/0. Installed `746904EEDFFC9A1D014C7EFA3CCAFC175BF2EA9FD8B8212FBE4E4312E1B7B84B`.

- L306: Added cleanup-only anchor semantics (`allowCleanupDrop` with empty WorkTypes means basket-only; explicit WorkTypes make a hybrid). Cleanup now stores into an accepting storage cell inside the anchor radius, or map-wide accepted storage for non-WorkType items, before ground. Biocoded items are filtered from stock/require availability and shown in Actual/Primary/Required tooltips. Build 0/0, tests 91/91, localization 0/0. Installed `0184C23D1A4210A896F8AD23245677B523AC8186782320466FF44389CBA8C66B`.

- L307: Moved anchor validity to Accept: empty WorkTypes is allowed as a draft, but saving requires a WorkType or the cleanup switch; Default writes an explicit all-WorkTypes standard set and X/Esc discards. Cleanup destinations now resolve accepted storage cells inside the anchor radius (or map-wide for non-WorkType), and the job tries direct placement before ground. Build 0/0, tests 91/91, localization 0/0. Installed `478C30667B63632DFC168EBC9ADFBA0BB85FC03B1B548706B0B8ED7CD472C7F4`.

- L308: Added copy/paste of the full anchor page from the float menu and configuration from inactive anchors. Cleanup now distributes items across distinct accepted storage cells, walking to each cell and trying direct placement; WorkType items stay within anchor-radius storage. Anchor draft validation/default behavior remains. Build 0/0, tests 91/91, localization 0/0. Installed `5D74D5CA0D3229274459656D94366696EBD0F98FA5006505AEFD73C435509FE1`.

- L309: Fixed queued pre-work duplicate insertion and anchor overlap categories (cleanup basket vs WorkTypes). Cleanup now distributes across distinct accepted cells, falls back map-wide when anchor storage is exhausted, and keeps WorkType items when no anchor exists. Added pre-work/queue and basket overlap checks to docs. Build 0/0, tests 91/91, localization 0/0. Installed `79C4645568A3E3393450B48F9A78D8DB25537FC86AB911EF9731FE067297CD7C`.

- L310: Pre-work cleanup added for the no-PUAH path (after dress jobs, before work; PUAH remains handoff-only). Cleanup now drops selected stacks then queues vanilla `HaulToCell` jobs to distinct accepted cells, with map-wide storage fallback before ground. Fixed queued pre-work duplicate insertion and basket/WorkType overlap classification. Build 0/0, tests 91/91, localization 0/0. Installed `D8268311FFB40412F972D42D5F60A96082ECE8CF80A38DDA264D0AD007409F9D`.

- L311: Cleanup now targets worn pieces replaced by the current plan so they are released after dressing. PUAH availability for pre-work is revalidated against the pawn's actual comp, so a stale type without the comp falls back to own cleanup. Native haul path and anchor storage distribution remain. Build 0/0, tests 91/91, localization 0/0. Installed `AD2C89BEA436B7D5210D4DFB37C11FC47D0A03D65B71D390B8BC196B872C4BF3`.

- L312: Added cleanup safety limits after observed FPS/job churn: one attempt per pawn per 2500 ticks, max 16 items per pass, and only target worn pieces when a removal job is already queued. Stale PUAH type without the pawn comp falls back to own cleanup. Build 0/0, tests 91/91, localization 0/0. Installed `D764B3C05FF7FAB50B5418ED1C89500EE724EC13EDC9F80640B02CE3FA53C55B`.

- L313: Replaced the drop-first cleanup with direct walk-and-place into reserved destination cells; pre-work now skips if the work target is already reserved. Cleanup remains capped/throttled, only targets worn pieces with queued removal, and uses buckets per destination. Build 0/0, tests 91/91, localization 0/0. Installed `70910CEEB2294160BC6592E71C967B4E8E6AF79CB57C21367B8503E2E6E47F77`.

- L314: Pre-work now reserves all thing targets (A/B/C) before dressing and releases them on failure, preventing two pawns from dressing for the same table/job. Cleanup is direct walk-and-place into reserved storage cells, capped 16 items per 2500 ticks. Build 0/0, tests 91/91, localization 0/0. Installed `82F5499D1C4E218D529D16A285F3E86514303E8AD2041E858CCAB1FC12B3EF05`.

- L315: Fixed the `ReleaseWorkTargets` NullReferenceException by guarding null map/reservation/job/targets. Cleanup now walks directly to each reserved destination cell and places the stack; pre-work reserves A/B/C thing targets before dressing. Added `[CleanupDestination]` logging for ground/storage decisions. Build 0/0, tests 91/91, localization 0/0. Installed `4DF2D942B207C862A62073C7EBBEED904A55769AEDDCFF3A0FD5606E9C4E4CB2`.

- L316: Cleanup storage lookup now uses `haulDestinationManager.AllGroupsListForReading` / `SlotGroup`/`StorageSettings`, so it covers stockpile zones as well as storage buildings and shelves. Added `[CleanupDestination]` logs and null guards for reservation release. Build 0/0, tests 91/91, localization 0/0. Installed `A3A3E7F90006C21066DD6F9DCAD57793D476E6B09C40DA9B7140DF5B04A2059D`.

- L317: Cleanup destinations now include compatible `IHaulDestination` containers (mannequins/outfit stands and bookcases) via `AllHaulDestinationsListForReading`; jobs transfer into the container's `ThingOwner`, while slot groups still use reserved cells. Build 0/0, tests 91/91, localization 0/0. Installed `10296600948C147A4DAC5CA75E48A07FF68974424D82BCB5DA61C1F6F5DD51B0`.

- L318: Pre-work loop and outfit-stand dress fixes. `EquipmentJobDefs.StoresReplaced` now includes `OutfitStandStore`, so replaced apparel is stored instead of dropped on the ground (regression from `a4f4ee8`). `FindOutfitStandApparel` skips stands the pawn cannot reserve, so an already-reserved stand is not re-chosen. `EquipmentPreWorkService` gained a per-pawn backoff (300 ticks after a dress job ends without `Succeeded`) and a plan budget (3 builds per 60 ticks), and it now checks `HasQueued`/`HasCurrent` before reserving: if a dress/cleanup job is already queued or running, the work job is re-enqueued last instead of starting undressed. Work-target reservation moved to after `jobQueue.RemoveAll` and before re-enqueue (the earlier `RemoveAll` released the reservation just made). WorkTargets now yield A and B only (target C removed). The `EndCurrentJob` postfix calls `NoteDressFailed` + `ReleaseClaimedBy` for tracked dress jobs that fail on their own (not on player interruption). Cleanup revalidation: required-def sets are registered per job and `JobDriver_CleanInventory.Notify_Starting` rebuilds `targetQueueA` from live inventory. PUAH: replaced apparel is marked via `PickUpAndHaulCompat.TryMarkItem` in `StoreOldApparel`. Perf: `PathCostCache` caches `Cost`/`Distance`; `DressingAnchorService` scores each anchor once. Fixed a `NoteDressFailed` NullReferenceException (`job.def` null guard) and added a `[StoreOldApparel]` ground-fallback log when a `store=True` transfer still falls through to the map. Build 0/0, tests 91/91, localization 0/0. Installed `ECCECDB6164E6DF76A8ED9AA0B52B44E6913D049309A845BEDDE4B4D7410CEB7`.

- L319: Inventory cleanup removed from pre-work. `EquipmentPreWorkService.TryPrepare` no longer calls `InventoryCleanupService.MarkForPickUpAndHaul` or `BuildJobs`; pre-work is a single dress pass that hands the pawn straight to the work job, so one less injected job and no cleanup churn between dress and work. Cleanup still runs on Equip Now and autonomous Equip Now; session-end/post-work cleanup remains pending per `docs/explanation/post-work-cleanup-plan.md`, whose contract already required this. No tests covered the removed path. Build 0/0, tests 91/91, localization 0/0. Installed `CD19F9C9E329D8378E3F55B6E3E84EDA8C2399DA5FA2C27ECD8D0E8A62449532`.

- L320: Store/drop split. `BuildApparelJobs` and both `BuildDressJobs` overloads now take an explicit `storeReplaced` flag instead of hardcoding `true`. Pre-work and autonomous idle pass `false`, so a replaced piece falls to the ground exactly like vanilla `Wear` (and like the vanilla free-cell fallback already did); Equip Now, `Equip now` apparel-only and the intent job pass `true` and keep running cleanup. The inventory float menu already offered both choices (`Wear apparel` = store, `Wear and drop replaced` = drop) and is unchanged. `EquipmentJobDefs.StoresReplaced` is now name-based through a new pure `IsStoreDefName`, so it no longer does six `DefDatabase` lookups and cannot throw on a missing def; added a test that every wear def name's store flag follows its `_Store` suffix (guards the `a4f4ee8` class of regression) and that `RemoveAllWorn_Store` stays out of it. Build 0/0, tests 92/92, localization 0/0. Installed `5D730DE23370863412C12DEB2178F45F31D9C9B6E520AF71555975DE5CB85988`.

- L321: Emergency givers skip pre-work dressing. A pawn starting a life-at-stake job (`FightFires`, urgent tending) used to get dress jobs queued in front of it, delaying firefighting and medical care. The identifier is vanilla's own `WorkGiverDef.emergency` bool — the "(E)" shown in the Work tab — so there is no name list to maintain and any mod marking a giver emergency is covered automatically. `EquipmentPreWorkRules.ShouldPrepare` takes a fifth `bool emergency` and returns `false` when it is set; `EquipmentPreWorkService.TryPrepare` passes `newJob.workGiverDef.emergency` and logs it in the `[PreWork] begin` line. The rule stays pure in `OrderedWork.Core`, so it remains testable without RimWorld types. Exact vanilla Core set (verified in `Data\Core\Defs\WorkGiverDefs\WorkGivers.xml`): `FightFires`, `PatientGoToBedEmergencyTreatment`, `DoctorTendEmergency`, `DoctorTendToSelfEmergency`; no DLC adds more. `DoctorRescue` is **not** marked emergency in vanilla, so rescue still dresses first — left as-is because the contract is the "(E)" flag, not a hand-picked list; revisit only if that proves wrong in play. Combat is untouched: no combat giver carries the flag, and think-tree emergencies (`Flee`, `AttackStatic`, `Wait_Combat`) already skip because `workGiverDef` is null. `EquipmentDressCancellationPatch` already cancels queued dress when a running dress is interrupted, so the only gap closed here is fresh emergency jobs. Extended `TestEquipmentPreWorkRules` with four assertions (emergency excluded, urgent tend excluded, routine tend still dressable, forced emergency still excluded) and renamed the test label. Build 0/0, tests 92/92, localization 0/0. Installed `0D34F2935FF89B77C28F8DFB5ACCD48D9418225FA384EC0FFE497EDE186071A3`.
