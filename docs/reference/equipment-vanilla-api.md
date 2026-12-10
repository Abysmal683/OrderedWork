---
title: equipment-vanilla-api
owner: TBD
sources:
  - docs/reference/equipment-vanilla-api.md
verified: 7d9fad6
status: stale
---

# Equipment and vanilla API boundaries

Last reviewed: **2026-11-26**.

This document records the vanilla behavior the equipment UI must respect. It is
the reference for replacing direct mutations with jobs and for diagnosing logs.

## Equipping

`Pawn_EquipmentTracker.AddEquipment(ThingWithComps)` logs an error when the pawn
already has a primary:

```text
Pawn ... got primaryInt equipment X while already having primaryInt equipment Y
```

Never call `AddEquipment` from a UI callback while a primary may exist. Use a
vanilla `JobDefOf.Equip` job, or drop the current primary first and wait until
the equipment tracker is clear.

## Wearing and forced apparel

- Vanilla forced state: `pawn.outfits.forcedHandler`.
- Read: `ForcedApparel`, `IsForced(apparel)`.
- Write: `SetForced(apparel, bool)`.
- The forced list may include apparel that is not currently worn.
- The apparel catalog must include worn and forced defs even when the current
  apparel policy filter would exclude them.

Ordered Work's own forced cells live in `PawnWorkOrder.equipmentOverrides`.
A UI lock must synchronize both stores; it must not treat the planned set as a
worn item.

## Removing and dropping

Use jobs; do not mutate `Pawn_ApparelTracker` or the equipment tracker directly
from the window:

| Action | Job |
|---|---|
| Remove worn apparel | `JobDefOf.RemoveApparel` |
| Drop primary | `JobDefOf.DropEquipment` |
| Wear | `JobDefOf.Wear` |
| Equip | `JobDefOf.Equip` |

`JobDefOf.RemoveApparel` and `DropEquipment` take time. If the destination is
the inventory, finish the transfer after the job ends.

## Temperature

Use the pawn stats, not the apparel insulation offsets:

- `StatDefOf.ComfyTemperatureMin` (`ComfyTemperatureMin`, default 0 °C) adds
  `Insulation_Cold` through `StatPart_GearStatOffset` with `subtract=true`.
- `StatDefOf.ComfyTemperatureMax` (`ComfyTemperatureMax`, default 40 °C) adds
  `Insulation_Heat`.

`pawn.GetStatValue(StatDefOf.Insulation_Cold/Heat)` reads the apparel stat and
is not the pawn's comfortable range. The header uses `ComfyTemperatureMin` /
`ComfyTemperatureMax` and formats them with `ToStringTemperature()`.

## Carried weight

`MassUtility.GearAndInventoryMass(pawn)` covers equipment, worn apparel and
inventory, but not `pawn.carryTracker.CarriedThing`. The workspace header adds
that carried stack explicitly and divides by `MassUtility.Capacity(pawn)`. The
capacity helper is the same one the vanilla stats panel and backpack-accessory
mods patch; `GetStatValue(CarryingCapacity)` alone can miss their expanded
capacity. Its tooltip breaks the total into equipment, apparel, inventory,
carried and capacity.

## Inventory targets

- Set demand: `InventoryTarget.Expected`, summed across every active set.
- Pawn adjustment: `PawnEquipmentOverride(kind="inventory")`, stored as a signed
  delta and a `mode` (`Dynamic` or `Fixed`).
- Effective target: `max(0, set sum + pawn delta)`.
- `EquipmentPlan.InventoryEntries` is the single `FromSets`/`Delta`/`Target`
  read model for the Required view and execution.
- A negative delta reduces set demand; a zero target still keeps a set-driven
  card visible.
- An override with no remaining set demand and a delta `<= 0` is pruned; a
  positive delta remains as a custom requirement.
- `Dynamic` only tops up and never trims surplus.
- `Fixed` tops up and trims surplus while the pawn is undrafted.
- Inventory execution is skipped while `pawn.Drafted`.

## Inventory transfer

Do not use `ThingOwner.TryAdd` for a spawned map item:

```text
Tried to add ... to ThingOwner but this thing is already in another container.
```

Use `ThingOwner.TryAddOrTransfer(thing)`. Attempt once; if it fails, leave the
item on the ground and stop retrying rather than logging every tick.

## Apparel policy filtering

`ApparelPolicy.filter` is a `ThingFilter`. `filter.Allows(thing)` is authoritative
for allowed defs, quality and hit-points; do not build a parallel policy filter.
Stock search applies it before considering candidates. Never overwrite
`pawn.outfits.CurrentApparelPolicy`.

When comparing a worn and a candidate apparel item:

- higher protection (sharp/blunt/heat average) wins;
- equal protection falls back to quality;
- a candidate that merely has more durability does not replace a
  policy-compliant worn item;
- a worn item that fails the policy may be replaced by one that passes.

Vanilla-forced apparel is never replaced by `Equip now` or the gizmo; selection
cells are checked against both `ForcedApparel` and worn items for which
`IsForced` is true.

## Planned versus worn

The UI must keep these states separate:

- **Worn**: `pawn.apparel.WornApparel` (actual).
- **Vanilla forced**: `forcedHandler.ForcedApparel`.
- **Ordered Work forced**: `equipmentOverrides`.
- **Planned**: the resolved plan's selected def.

Only actual worn/forced equipment can be locked as a worn object. A planned-only
item is a `P` ghost in Cells and must not be summarized as worn.

## Current implementation

- `EquipmentTransferTracker` finishes an inventory destination after a job.
- `EquipmentDressTracker` tracks equipment jobs and can cancel them for a Thing.
- `EquipmentCatalogBuilder` includes worn/forced defs in its cache key.
- The remaining simplification target is documented in
  `docs/explanation/equipment-technical-debt.md`.
