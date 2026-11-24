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

### Existing tick budgets

`HourFocusService` runs once per 2500 ticks. VSE discovery retries every 300 ticks. Stat/skill tooltips cache for 60 ticks.

## Rules

- Game logic: ticks or explicit events.
- UI: revision checks, not FPS.
- Refresh settings may only affect view snapshots.
- A cache without a documented invalidation path is not allowed.
