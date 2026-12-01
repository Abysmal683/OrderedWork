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

            IEnumerable<Apparel> candidates = pawn.Map.listerThings.ThingsOfDef(def)
                .OfType<Apparel>()
                .Where(value => value.Spawned && value.Wearer == null && !value.IsForbidden(pawn))
                .Where(value => InSearchArea(pawn, value, searchRadiusOverride, wholeMap))
                .Where(value => PolicyAllows(pawn, value))
                .Where(value => pawn.CanReserve(value))
                .OrderByDescending(ApparelProtection)
                .ThenByDescending(ThingQuality)
                .ThenBy(value => value.Position.DistanceToSquared(pawn.Position));
            foreach (Apparel candidate in candidates)
            {
                if (pawn.CanReach(candidate, PathEndMode.ClosestTouch, Danger.Deadly))
                {
                    return candidate;
                }
            }
            return null;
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

            IEnumerable<ThingWithComps> candidates = pawn.Map.listerThings.ThingsOfDef(def)
                .OfType<ThingWithComps>()
                .Where(value => value.Spawned && !value.IsForbidden(pawn))
                .Where(value => InSearchArea(pawn, value, searchRadiusOverride, wholeMap))
                .Where(value => pawn.CanReserve(value))
                .OrderByDescending(ThingQuality)
                .ThenByDescending(ThingDurability)
                .ThenBy(value => value.Position.DistanceToSquared(pawn.Position));
            foreach (ThingWithComps candidate in candidates)
            {
                if (pawn.CanReach(candidate, PathEndMode.ClosestTouch, Danger.Deadly))
                {
                    return candidate;
                }
            }
            return null;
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
                .Where(value => InSearchArea(pawn, value, searchRadiusOverride, wholeMap))
                .Where(value => pawn.CanReserve(value))
                .Where(value => pawn.inventory.innerContainer.CanAcceptAnyOf(value, true))
                .Where(value => pawn.CanReach(value, PathEndMode.ClosestTouch, Danger.Deadly))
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
            if (candidate == null)
            {
                return false;
            }
            if (current == null)
            {
                return true;
            }
            bool currentAllowed = PolicyAllows(pawn, current);
            bool candidateAllowed = PolicyAllows(pawn, candidate);
            if (currentAllowed != candidateAllowed)
            {
                return !currentAllowed;
            }
            if (!candidateAllowed)
            {
                return false;
            }
            return CompareApparel(candidate, current) > 0;
        }

        private static int CompareApparel(Apparel left, Apparel right)
        {
            int protection = ApparelProtection(left).CompareTo(ApparelProtection(right));
            return protection != 0 ? protection : ThingQuality(left).CompareTo(ThingQuality(right));
        }

        private static float ApparelProtection(Apparel apparel)
        {
            return (apparel.GetStatValue(StatDefOf.ArmorRating_Sharp)
                + apparel.GetStatValue(StatDefOf.ArmorRating_Blunt)
                + apparel.GetStatValue(StatDefOf.ArmorRating_Heat)) / 3f;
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
