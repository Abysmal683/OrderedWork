using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    internal enum EquipmentAnchorKind
    {
        None,
        WorkTable,
        Bed,
        OutfitStand,
        Mannequin,
        Container,
        Stockpile
    }

    internal sealed class EquipmentAnchor
    {
        public EquipmentAnchorKind Kind { get; set; }
        public Thing? Thing { get; set; }
        public Zone? Zone { get; set; }
        public IntVec3 Position { get; set; }
        public StoragePriority Priority { get; set; } = StoragePriority.Normal;

        public bool CanAccept(Thing? item)
        {
            if (Kind == EquipmentAnchorKind.WorkTable
                || Kind == EquipmentAnchorKind.Bed)
            {
                return true;
            }
            if (item == null) return false;
            if (Thing is Building_OutfitStand outfitStand)
            {
                return outfitStand.CanEverStoreThing(item)
                    && ((IHaulDestination)outfitStand).Accepts(item);
            }
            if (Thing is Building_Storage storage) return storage.Accepts(item);
            if (Zone is Zone_Stockpile stockpile) return stockpile.Accepts(item);
            if (Thing is IThingHolder holder)
            {
                return holder.GetDirectlyHeldThings()?.CanAcceptAnyOf(item, false)
                    == true;
            }
            return false;
        }
    }

    /// <summary>
    /// B6.B1 anchor discovery. Worktable/bed are the exact current-job targets;
    /// mannequin/container/stockpile are scored by path cost, never by
    /// unrelated tables elsewhere on the map.
    /// </summary>
    internal static class EquipmentAnchorResolver
    {
        internal static EquipmentAnchor FindForJob(Pawn pawn, Job? job, Thing? item,
            PathCostCache pathCosts, int? radiusOverride = null, bool wholeMap = false)
        {
            EquipmentAnchor none = new EquipmentAnchor
            {
                Kind = EquipmentAnchorKind.None,
                Position = pawn?.Position ?? IntVec3.Invalid
            };
            if (pawn?.Map == null || job == null) return none;

            Thing? target = job.targetA.Thing ?? job.targetB.Thing;
            if (target is Building_WorkTable)
            {
                return FromThing(EquipmentAnchorKind.WorkTable, target);
            }
            if (target is Building_Bed)
            {
                return FromThing(EquipmentAnchorKind.Bed, target);
            }

            EquipmentAnchor? best = null;
            float bestCost = float.MaxValue;
            int radius = radiusOverride
                ?? OrderedWorkMod.Settings?.equipmentSearchRadius ?? 30;

            foreach (Thing thing in pawn.Map.listerThings.AllThings)
            {
                if (thing == null || !thing.Spawned || thing == pawn
                    || !(thing is IThingHolder) || thing is Pawn
                    || !InRange(pawn, thing.Position, radius, wholeMap)
                    || !CanHold(thing, item))
                {
                    continue;
                }
                EquipmentAnchorKind kind = thing is Building
                    ? EquipmentAnchorKind.Container
                    : EquipmentAnchorKind.Mannequin;
                float cost = pathCosts.Cost(pawn, thing);
                if (cost < bestCost)
                {
                    best = FromThing(kind, thing);
                    bestCost = cost;
                }
            }

            foreach (Zone zone in pawn.Map.zoneManager.AllZones)
            {
                if (!(zone is Zone_Stockpile stockpile) || item == null
                    || !stockpile.Accepts(item) || stockpile.Cells.Count == 0
                    || !InRange(pawn, stockpile.Cells[0], radius, wholeMap))
                {
                    continue;
                }
                IntVec3 cell = stockpile.Cells.FirstOrDefault(value =>
                    pawn.CanReach(value, PathEndMode.ClosestTouch, Danger.Deadly));
                if (!cell.IsValid) continue;
                float cost = pathCosts.Cost(pawn, cell);
                if (cost < bestCost)
                {
                    best = new EquipmentAnchor
                    {
                        Kind = EquipmentAnchorKind.Stockpile,
                        Zone = stockpile,
                        Position = cell
                    };
                    bestCost = cost;
                }
            }

            return best ?? none;
        }

        internal static EquipmentAnchor FindStorageForItem(Pawn pawn, Thing item,
            PathCostCache pathCosts, IntVec3 origin, int? radiusOverride = null,
            bool wholeMap = false)
        {
            EquipmentAnchor none = new EquipmentAnchor
            {
                Kind = EquipmentAnchorKind.None,
                Position = origin
            };
            if (pawn?.Map == null || item == null) return none;

            EquipmentAnchor? best = null;
            float bestCost = float.MaxValue;
            int bestPriority = -1;
            int radius = radiusOverride
                ?? OrderedWorkMod.Settings?.equipmentSearchRadius ?? 30;

            foreach (Thing thing in pawn.Map.listerThings.AllThings)
            {
                if (thing == null || !thing.Spawned || thing == pawn
                    || thing is Pawn || !InRange(origin, thing.Position, radius, wholeMap))
                {
                    continue;
                }
                EquipmentAnchorKind kind;
                StoragePriority priority;
                if (thing is Building_OutfitStand outfitStand)
                {
                    StorageSettings? outfitSettings = outfitStand.StoreSettings;
                    if (outfitSettings == null
                        || !outfitStand.CanEverStoreThing(item)
                        || !outfitSettings.AllowedToAccept(item)
                        || !((IHaulDestination)outfitStand).Accepts(item)
                        || (item is Apparel apparel
                            && !outfitStand.HasRoomForApparelOfDef(apparel.def)))
                    {
                        continue;
                    }
                    kind = EquipmentAnchorKind.OutfitStand;
                    priority = outfitSettings.Priority;
                }
                else if (thing is Building_Storage storage)
                {
                    StorageSettings? storageSettings = storage.GetStoreSettings();
                    if (storageSettings == null || !storage.Accepts(item)) continue;
                    kind = EquipmentAnchorKind.Container;
                    priority = storageSettings.Priority;
                }
                else if (thing is IThingHolder holder)
                {
                    if (holder.GetDirectlyHeldThings()?.CanAcceptAnyOf(item, false) != true)
                    {
                        continue;
                    }
                    kind = EquipmentAnchorKind.Mannequin;
                    priority = StoragePriority.Normal;
                }
                else
                {
                    continue;
                }

                float cost = pathCosts.Cost(pawn, thing);
                if ((int)priority > bestPriority
                    || ((int)priority == bestPriority && cost < bestCost))
                {
                    best = FromThing(kind, thing);
                    best.Priority = priority;
                    bestCost = cost;
                    bestPriority = (int)priority;
                }
            }

            foreach (Zone zone in pawn.Map.zoneManager.AllZones)
            {
                if (!(zone is Zone_Stockpile stockpile) || !stockpile.Accepts(item)
                    || stockpile.Cells.Count == 0
                    || !InRange(origin, stockpile.Cells[0], radius, wholeMap))
                {
                    continue;
                }
                IntVec3 cell = stockpile.Cells.FirstOrDefault(value =>
                    pawn.CanReach(value, PathEndMode.ClosestTouch, Danger.Deadly));
                if (!cell.IsValid) continue;
                StorageSettings? zoneSettings = stockpile.GetStoreSettings();
                if (zoneSettings == null) continue;
                int priority = (int)zoneSettings.Priority;
                float cost = pathCosts.Cost(pawn, cell);
                if (priority > bestPriority
                    || (priority == bestPriority && cost < bestCost))
                {
                    best = new EquipmentAnchor
                    {
                        Kind = EquipmentAnchorKind.Stockpile,
                        Zone = stockpile,
                        Position = cell,
                        Priority = zoneSettings.Priority
                    };
                    bestCost = cost;
                    bestPriority = priority;
                }
            }

            return best ?? none;
        }

        private static bool InRange(IntVec3 origin, IntVec3 cell, int radius,
            bool wholeMap)
        {
            return wholeMap || cell.DistanceTo(origin) <= radius;
        }
        private static EquipmentAnchor FromThing(EquipmentAnchorKind kind, Thing thing)
        {
            return new EquipmentAnchor
            {
                Kind = kind,
                Thing = thing,
                Position = thing.Position
            };
        }

        private static bool CanHold(Thing thing, Thing? item)
        {
            if (item == null || !(thing is IThingHolder holder)) return false;
            return holder.GetDirectlyHeldThings()?.CanAcceptAnyOf(item, false) == true;
        }

        private static bool InRange(Pawn pawn, IntVec3 cell, int radius, bool wholeMap)
        {
            return wholeMap || cell.DistanceTo(pawn.Position) <= radius;
        }
    }
}
