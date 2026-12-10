---
title: pre-work-equipment-analysis
owner: TBD
sources:
  - docs/explanation/pre-work-equipment-analysis.md
verified: 7d9fad6
status: stale
---

# Pre-work equipment analysis

Last reviewed: **2026-11-24**.

> **Update 2026-12-07:** B6 anchor decisions are consolidated in
> `odd/tasks/equipment-next-batches.md` under "B6 approved design".
> The current design uses a two-radius automatic search plus an optional explicit
> storage/zone dressing anchor, reuses the existing pre-work planner, and does not
> add a new dressing building or custom danger detection. Revision 2026-12-07:
> B6.1.1 uses one local search area and does not select storage by content;
> explicit B6.2 anchors are checked by WorkType/range only. The older “whole-map
> anchor” and “no storage gizmo” recommendations below are historical analysis,
> not the approved runtime plan.
>
> **Implementation note 2026-12-08:** explicit anchors are scoped by
> `mapUniqueId`. Their search area follows the orbital trade beacon model:
> traverse passable regions from the center, never enter a door region, and keep
> only cells inside the configured radius. This handles open rooms and outdoors
> while walls still block the area. Competing anchors raise a persistent,
> opt-out alert instead of a temporary message.


## Goal

Delay a pawn's autonomous work just enough to dress first, without losing the chosen work job.

## Current behavior

- `Equip now` is manual.
- No pre-work trigger exists.
- Search area uses the current worktable target if present; otherwise the pawn.
- Automatic pre-work dressing cannot yet know a worktable before the work job exists.

## Hook options

### A. Broad `Pawn_JobTracker` hook

Hook `TryTakeOrderedJob` or `StartJob`.

Pros:

- sees the exact job that would start.

Cons:

- affects all jobs, not only work;
- recursion risk when queueing dress jobs;
- hard cancellation and re-entry;
- target/reservation invalidation while delayed;
- easy to create job loops.

High risk. Do not use as the first solution.

### B. ThinkNode / JobGiver before work

Insert a narrow pre-work node before the work giver.

Pros:

- the work job is not created yet, so it cannot be lost;
- after dressing, the normal think tree regenerates work;
- no direct job cancellation.

Cons:

- need to know the WorkType before a work job exists;
- a custom multi-step dress job is required;
- think-tree priority must not starve work.

This is the safest direction.

### C. Intercept the returned work job

Postfix the WorkGiver job result, or narrowly inspect the work job before it starts.

Pros:

- WorkType and worktable target are known;
- the search area can center on the actual worktable.

Cons:

- returning a different job requires preserving or regenerating the original;
- the original job may hold target assumptions;
- needs a one-shot marker to avoid requeueing forever.

Use only after A/B are evaluated and with a narrow work-job filter.

## Worktable anchor

If the work job is already assigned, its `targetA`/`targetB` may expose a `Building_WorkTable`.

Search around that cell, not the pawn. If no worktable is assigned yet:

- search around the pawn, or
- use an explicit configurable anchor per WorkType.

Vanilla has no reliable `WorkType -> worktable` mapping. Do not invent one.

## Common Sense precedent

The mod is **Common Sense** (Steam `1561769193`), not Simple Logic. Its source is at `catgirlfighter/RimWorld_CommonSense`.

Relevant implementation:

- Harmony patch: `Pawn_JobTracker.StartJob`.
- Prefix conditions:
  - colonist;
  - `jobQueue.Count == 0`;
  - not `fromQueue`;
  - not `newJob.playerForced`;
  - valid, reachable, non-forbidden target.
- Creates an opportunistic cleaning job.
- Preserves the original job with:

```csharp
__instance.jobQueue.EnqueueFirst(newJob);
__instance.jobQueue.EnqueueFirst(job);
return false;
```

- `return false` suppresses the original start.
- The cleaning job runs first, then the original job from the queue.
- It only triggers when the queue is empty and the job is not player-forced, avoiding loops.
- It accesses the pawn through a `Pawn_JobTracker` subclass crutch because the field is private.

This is a proven shape for “delay, do not lose” on `StartJob`.

For equipment, the same shape works, but multiple `Wear` jobs may be needed:

```text
queue head: [Wear A, Wear B, original work job]
```

Enqueue the original first, then enqueue wear jobs in reverse order so the first dress job is at the head.

Do not use `TryTakeOrderedJob`; `StartJob` plus an empty queue is more precise and follows the Common Sense precedent.

## Capturing the worktable

At `StartJob`, the work job is known:

- inspect `newJob.targetA.Thing` and `newJob.targetB.Thing`;
- if one is `Building_WorkTable`, center the search there;
- if one is `Building_Bed` for medical work, center on the bed/room;
- if no worktable target, do not use the pawn blindly.

## No worktable cases

### Fishing / hunting

The target is an animal or fishing spot, usually far from the equipment stockpile. Searching around the pawn is likely wrong.

Use a storage anchor instead:

1. nearest valid outfit stand;
2. home area / stockpile center;
3. pawn only as last resort.

### Cleaning

The target is filth. If it is in/near the home area, pawn/room anchor is acceptable. If it is far away, do not force a long trip just to dress; skip or use the home anchor.

### Medical

A medical bed is a building target. Use the bed/room anchor; this is the easy case.

### Work without a fixed bench

Use an explicit search anchor policy:

```text
Worktable/Bed target
  -> outfit stand / stockpile near it
  -> home area/stockpile
  -> pawn
```

Do not invent a `WorkType -> worktable` mapping.

## Recommendation

1. Add a narrow `StartJob` prefix modeled on Common Sense.
2. Only delay autonomous, non-forced work jobs with an empty queue.
3. Preserve the original in the queue before the dress jobs.
4. Center worktable/medical searches on the actual target building.
5. For fishing, hunting and far cleaning, prefer home/stockpile anchor over pawn.
6. If no apparel is found, start the original job unchanged.
7. Keep the equipment master toggle and search-area toggle gating all of it.
## Anchor options without a worktable

### Outfit stand

Vanilla `Building_OutfitStand` already implements `IApparelSource` and has apparel storage.

Pros:

- already exists;
- already familiar;
- can store/equip apparel;
- no new building, zone or UI;
- works as a natural “dress before leaving” point.

Cons:

- not per WorkType unless an extra gizmo is added;
- capacity/stock is limited by the stand.

Recommendation: use the nearest outfit stand with a valid item before falling back to generic storage.

### Dedicated beacon/building

A new “Dress Point” building.

Pros:

- explicit;
- can be assigned to a WorkType;
- visible and easy to explain.

Cons:

- new def, texture, gizmo, persistence and UI;
- redundant if an outfit stand already exists;
- only worth it if the player needs per-WorkType anchors.

Use only if outfit stands are insufficient.

### Keyword/name match

Search a stockpile whose name contains “fishing”, “hunting”, etc.

Pros:

- no new UI or building.

Cons:

- brittle and hidden;
- localization-dependent;
- name collisions;
- players must know the convention;
- no reliable data contract.

Do not use this as the primary solution.

### Gizmo on every storage

Add a “dress anchor” gizmo to every storage building.

Pros:

- explicit;
- uses existing storage.

Cons:

- gizmo clutter on every building;
- stockpile zones are not buildings and have no equivalent gizmo;
- more persistence and compatibility surface;
- hard to explain which storage wins.

Do not put a gizmo on every storage.

## Recommended anchor ladder

```text
1. worktable / medical bed target
2. nearest outfit stand with a valid item
3. nearest storage/home/stockpile area
4. pawn position
```

No keyword matching. No per-storage gizmos. A dedicated beacon remains a later optional feature only if the outfit-stand path is not enough.
## Short jobs and duration

Vanilla does not expose a reliable duration for a `Job` before it starts. A `JobDef` has no `expectedTicks`; distance, skill, target and interruptions all change duration.

Possible approaches:

### A. Historical job-duration tracker

Hook `StartJob`/`EndCurrentJob`, record successful elapsed ticks by `JobDef` or `WorkGiverDef`, and keep an EWMA.

Pros:

- adapts to the colony;
- no hardcoded duration table;
- lets a threshold skip short jobs.

Cons:

- first run is unknown;
- modded jobs need samples;
- interruptions pollute samples;
- extra hooks and state.

### B. WorkGiver/JobDef allowlist

Only trigger pre-work dressing for configured long jobs/WorkTypes.

Examples to skip by default:

- CleanFilth;
- HaulToCell / HaulToContainer;
- Flick;
- Refuel;
- Open/use door;
- urgent tending/medical;
- forced jobs.

Examples to consider:

- DoBill;
- Research;
- Mining/constructing;
- hunting/fishing;
- jobs with a worktable target.

This is the simplest v1 filter.

### C. Hybrid

- Use the allowlist when no duration sample exists.
- After enough successful samples, use an EWMA threshold.
- Keep a per-WorkType override.

Recommendation: ship allowlist first, add measured duration later only if players need it.

## StartJob conflict and queue accumulation

Common Sense only adds when:

- `jobQueue.Count == 0`;
- `fromQueue == false`;
- `playerForced == false`.

An equipment prefix should use the same guard. Then at most one opportunistic batch is added per job cycle:

```text
original job
  + N Wear jobs
```

There is no unbounded accumulation from our side because:

- `fromQueue` is true when the queued `Wear` jobs start;
- after the queue exists, other work jobs do not trigger a new batch;
- no per-tick check.

If another mod also respects the empty-queue guard, whoever runs first wins and the other skips. If another mod ignores the guard, no patch can guarantee it will not append.

Harmony priority choice:

- `Priority.Last`: minimum disruption to other mods; if Common Sense already queued, equipment skips that cycle.
- `Priority.First`: equipment wins; other opportunistic mods see a non-empty queue and skip.

Do not use `TryTakeOrderedJob` for this.

## Forced/direct jobs

Never delay:

- `newJob.playerForced`;
- direct player orders;
- drafted/urgent jobs;
- tend/fire/medical emergencies;
- jobs already coming from the queue.

Forced jobs must start immediately. The equipment plan waits for a later autonomous job.
## Common Sense cleaning is optional

Common Sense exposes `clean_before_work` as a setting (and related cleaning toggles). It is not mandatory.

We should not reimplement cleaning. Keep our pre-work task separate and provide a small extension point for future pre-work tasks.

## Dress before cleaning or work

The compatible queue shape is:

```text
[dress jobs..., other pre-work jobs..., original work job]
```

If Common Sense queued `[cleaning, original]`, insert dress jobs at the head instead of appending after cleaning.

At `StartJob`:

1. Ignore forced, queued, urgent and non-work jobs.
2. If the queue is empty, enqueue the original and then the dress jobs.
3. If the queue already contains the original job, prepend the dress jobs.
4. Return false so the original does not start yet.

This preserves every queued job and puts dressing first.

## Eating, rest and needs

Do not intercept non-work jobs:

- ingest/eating;
- sleep/rest;
- joy;
- urinal/toilet or similar needs;
- tending/fire/urgent rescue.

Only intercept jobs with a work giver/WorkType that passed the allowlist. Adding equipment must never strip existing gear; it only adds `Wear` jobs.

## Future API

A small registry is enough:

```text
PreWorkTaskProvider
  CanRun(pawn, workJob, context) -> bool
  BuildJobs(pawn, workJob, context) -> List<Job>
  Priority -> int
```

Our dress provider is the first implementation. Other mods can register additional pre-work tasks without patching `StartJob` themselves. Do not expose internal queue mutation as public API unless necessary.
## Approved v1 behavior

- StartJob prefix at `Priority.Last`.
- Preserve the original queue.
- Prepend dress jobs so order is `dress -> other pre-work -> original`.
- Exclude ingest, sleep/rest, joy and other need jobs.
- Never delay forced/direct jobs.
- Use the short-job allowlist.

## Tending and medical work

Tending is a WorkGiver job, so it reaches the pre-work hook.

**Shipped:** the gate skips only givers carrying vanilla's own `WorkGiverDef.emergency`
flag — the "(E)" shown in the Work tab — instead of a hand-picked job-name list. In
vanilla Core that is exactly four: `FightFires`, `PatientGoToBedEmergencyTreatment`,
`DoctorTendEmergency` and `DoctorTendToSelfEmergency`. No DLC adds more.

Vanilla does **not** mark these emergency, so they still dress first: routine
`TendPatient` (`DoctorTendToHumanlikes`), `DoctorRescue`, `FeedPatient` and medical
`DoBill`. Combat is unrelated — no combat giver carries the flag.

The flag is maintained by vanilla and by any mod, so the skip list cannot drift, and
it is exactly what the player sees in the Work tab.

Reason: tending can be life-saving, its target is a patient/bed rather than a normal bench, and a dressing detour can be harmful.

Consequences:

- A doctor does **not** automatically dress before *urgent* tending; routine tending still dresses first.
- The doctor can still use `Equip now`.
- The original broader exclusion below was **not** shipped, and the bleeding-rate threshold was never implemented — the flag is enough for the shipped rule. Revisit only if routine tending proves harmful in play.
- Patient bed rest is non-work and is already excluded.
## Doctor dress threshold

Proposal:

- estimate dressing time: 0.5 hour;
- require at least 1.5 hours of patient life remaining;
- otherwise treat as emergency and skip.

Safety-first v1:

- still skip `TendPatient` and all medical/urgent jobs;
- use `HealthAIUtility.ShouldBeTendedNowByPlayer` and vanilla medical urgency checks;
- only later add the 1.5-hour bleeding estimate after verifying the exact bleed-rate units.

Do not guess the bleeding formula. A wrong estimate is worse than a conservative skip.

## V1 long-job allowlist

Include:

- `DoBill` (crafting, cooking, smithing, tailoring, art, refining, stonecutting);
- `Research`;
- `Mine`;
- `ConstructFinishFrames`, `Deconstruct`, `Repair`, `SmoothFloor`, `SmoothWall`;
- `Hunt`, `Fish`, `FishAnimal`;
- `Train`, `Tame`;
- optionally `Sow`, `Harvest`, `CutPlant` with a per-WorkType cooldown.

Exclude:

- `HaulToCell`, `HaulToContainer`;
- `CleanFilth`;
- `Flick`;
- `Refuel`;
- `Ingest`;
- `Rescue`;
- `FeedPatient`;
- `TendPatient`;
- `TendEntity`;
- `PrisonerBloodfeed`;
- patient bed rest;
- fire/urgent/forced jobs.

## Search anchor

Confirmed order:

```text
worktable
medical bed
outfit stand
zone/storage/home
```

If none exists, do not delay the work. `Equip now` remains manual.

## Direct item versus waiting at the anchor

`Wear` is a direct-to-item job: the pawn walks to the apparel and equips it.

The anchor is only a search/source center. It does not require the pawn to wait at the outfit stand.

Direct-to-item remains v1. A later outfit-stand choreography can use a dedicated job if needed.

## Debug

Every pre-work decision should log under `OrderedWorkLogCategory.Equipment`:

- job def and WorkType;
- target table/bed/outfit/storage;
- anchor cell;
- allowlist result;
- missing apparel count;
- queue size before/after;
- skip reason;
- doctor/patient emergency check.

Log once per decision, never per frame.
## Medical urgency: use vanilla

Do not invent a bleeding formula.

Use the game's existing medical signals:

- `HealthAIUtility.ShouldBeTendedNowByPlayerUrgent(patient)`;
- `HealthAIUtility.ShouldBeTendedNowByPlayer(patient)`;
- `HealthAIUtility.ShouldSeekMedicalRestUrgent(patient)`;
- `HealthAIUtility.ShouldHaveSurgeryDoneNow(patient)`;
- `Alert_NeedDoctor`.

V1:

- skip all tending/urgent medical pre-work;
- doctor uses `Equip now`;
- no custom bleeding math;
- no medicine-mod-specific logic.

Future compatibility:

- read vanilla urgency first;
- allow a later non-urgent Doctor threshold only through a documented adapter;
- never override a medicine mod's urgency decision.
