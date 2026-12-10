---
title: performance
owner: TBD
sources:
  - docs/explanation/performance.md
verified: 7d9fad6
status: stale
---

# Frame-time and update strategy

Last reviewed: **2026-11-24**.

The mod must not tie gameplay rules to frame rate. UI draw runs every frame; work rules run on ticks or explicit events.

## Applied

### Cached active profile

`WorkConfigStore.LoadCachedActive` caches the active profile and selected profile name. Saves, pending writes and profile selection invalidate it.

### Work Control lane cache

`WorkControlRows.BuildLane` caches the ordered `WorkTypeDef` list per pawn by `PawnWorkOrder.orderVersion`. The cache also refreshes at most every 60 ticks.

### Work Control filter snapshot

`GetFilteredColonists` caches the filtered pawn list by search text, Work filter, invert flag, scope and colonist count. It refreshes at most every 60 ticks; filter changes invalidate it through the signature.

### Equipment catalog

`EquipmentCatalogBuilder` caches catalog snapshots by body, apparel policy ID and a hash of allowed def names. Entries are cleared on game load/start and capped at 32 with FIFO eviction.

### Equipment sets

`EquipmentSetStore.LoadCached` uses a 250-tick TTL. Saves and deletes invalidate it. The gizmo uses the cached list.

### Equipment badges

The current-gear badge map is cached by pawn, `orderVersion` and 60 ticks. Equipment assignment/override changes invalidate it.

### Equipment runtime

Execution uses `ListerThings.ThingsOfDef`, vanilla reservations, one bounded resolver pass and no per-tick re-equip loop. Pre-work only runs from `StartJob`; cancellation only from `EndCurrentJob`.

### Equipment stock search order

`ListerThings.ThingsOfDef(def)` is the cheapest entry point: it is a def-indexed
lookup, not a map scan. The recommended filter order is:

```text
def index
→ Spawned / Wearer / forbidden
→ search area distance
→ apparel policy Allows
→ CanReserve
→ quality/durability/protection ranking
→ CanReach only for the first ranked usable candidate
```

`CanReach` is pathfinding and must stay last; `GetStatValue` for protection is a
computed stat and should run after cheap filters, ideally cached by
def+stuff+quality within one search. Inventory and worn lists are small
in-memory sources and should be read before the ground search.

`FindAvailableApparel` and `FindAvailableEquipment` now run the area/policy/
reserve filters before sorting and call `CanReach` only while walking the
ranked candidates. The remaining inventory-haul helper still filters the full
list before sorting; keep it separate from candidate selection.

### Existing tick budgets

`HourFocusService` runs once per 2500 ticks. VSE discovery retries every 300 ticks. Stat/skill tooltips cache for 60 ticks.

## Rules

- Game logic: ticks or explicit events.
- UI: revision checks, not FPS.
- Refresh settings may only affect view snapshots.
- A cache without a documented invalidation path is not allowed.
