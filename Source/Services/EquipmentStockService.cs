using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>
    /// RimWorld stock adapter: finds reachable, unforbidden and reservable apparel,
    /// primary equipment or inventory items. It never reserves or mutates a Thing.
    /// </summary>
    internal static class EquipmentStockService
    {
        public static Apparel? FindAvailableApparel(
            Pawn pawn,
            string defName,
            int? searchRadiusOverride,
            bool wholeMap)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || pawn.Map == null)
            {
                return null;
            }

            return pawn.Map.listerThings.ThingsOfDef(def)
                .OfType<Apparel>()
                .Where(value => value.Spawned && value.Wearer == null && !value.IsForbidden(pawn))
                .Where(value => PolicyAllows(pawn, value))
                .Where(value => pawn.CanReserve(value))
                .Where(value => pawn.CanReach(value, PathEndMode.ClosestTouch, Danger.Deadly))
                .Where(value => InSearchArea(pawn, value, searchRadiusOverride, wholeMap))
                .OrderByDescending(ThingQuality)
                .ThenByDescending(ThingDurability)
                .ThenBy(value => value.Position.DistanceToSquared(pawn.Position))
                .FirstOrDefault();
        }

        public static ThingWithComps? FindAvailableEquipment(
            Pawn pawn,
            string defName,
            int? searchRadiusOverride,
            bool wholeMap)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || pawn.Map == null)
            {
                return null;
            }

            return pawn.Map.listerThings.ThingsOfDef(def)
                .OfType<ThingWithComps>()
                .Where(value => value.Spawned && !value.IsForbidden(pawn))
                .Where(value => pawn.CanReserve(value))
                .Where(value => pawn.CanReach(value, PathEndMode.ClosestTouch, Danger.Deadly))
                .Where(value => InSearchArea(pawn, value, searchRadiusOverride, wholeMap))
                .OrderByDescending(ThingQuality)
                .ThenByDescending(ThingDurability)
                .ThenBy(value => value.Position.DistanceToSquared(pawn.Position))
                .FirstOrDefault();
        }

        public static List<Thing> FindAvailableInventoryThings(
            Pawn pawn,
            ThingDef def,
            int? searchRadiusOverride,
            bool wholeMap)
        {
            if (pawn.Map == null || pawn.inventory?.innerContainer == null)
            {
                return new List<Thing>();
            }

            return pawn.Map.listerThings.ThingsOfDef(def)
                .Where(value => value.Spawned && !value.IsForbidden(pawn))
                .Where(value => value.stackCount > 0)
                .Where(value => pawn.CanReserve(value))
                .Where(value => pawn.CanReach(value, PathEndMode.ClosestTouch, Danger.Deadly))
                .Where(value => InSearchArea(pawn, value, searchRadiusOverride, wholeMap))
                .Where(value => pawn.inventory.innerContainer.CanAcceptAnyOf(value, true))
                .OrderByDescending(ThingQuality)
                .ThenByDescending(ThingDurability)
                .ThenByDescending(value => value.MarketValue)
                .ThenBy(value => value.Position.DistanceToSquared(pawn.Position))
                .ToList();
        }

        private static int ThingQuality(Thing thing)
        {
            return thing.TryGetQuality(out QualityCategory quality) ? (int)quality : 0;
        }

        private static float ThingDurability(Thing thing)
        {
            return thing.def.useHitPoints && thing.MaxHitPoints > 0
                ? (float)thing.HitPoints / thing.MaxHitPoints
                : 0f;
        }

        internal static bool ShouldReplaceApparel(Pawn pawn, Apparel current, Apparel candidate)
        {
            if (current == null || candidate == null)
            {
                return candidate != null;
            }
            if (ThingQuality(candidate) > ThingQuality(current))
            {
                return true;
            }
            bool currentAllowed = PolicyAllows(pawn, current);
            bool candidateAllowed = PolicyAllows(pawn, candidate);
            return !currentAllowed && candidateAllowed;
        }

        private static bool PolicyAllows(Pawn pawn, Thing thing)
        {
            ApparelPolicy? policy = pawn?.outfits?.CurrentApparelPolicy;
            return policy?.filter == null || policy.filter.Allows(thing);
        }

        private static bool InSearchArea(Pawn pawn, Thing thing, int? searchRadiusOverride, bool wholeMap)
        {
            if (wholeMap || OrderedWorkMod.Settings == null || !OrderedWorkMod.Settings.equipmentSearchAreaEnabled)
            {
                return true;
            }

            IntVec3 center = SearchCenter(pawn);
            int radius = searchRadiusOverride ?? OrderedWorkMod.Settings.equipmentSearchRadius;
            return thing.Position.DistanceTo(center) <= radius;
        }

        private static IntVec3 SearchCenter(Pawn pawn)
        {
            Thing? target = pawn.CurJob?.targetA.Thing ?? pawn.CurJob?.targetB.Thing;
            return target is Building_WorkTable ? target.Position : pawn.Position;
        }
    }
}
