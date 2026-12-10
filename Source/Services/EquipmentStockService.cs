using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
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
            bool wholeMap,
            PathCostCache? cache = null,
            EquipmentSearchOrigin? origin = null)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || pawn.Map == null)
            {
                return null;
            }

            IEnumerable<Apparel> candidates = GroundThings(pawn, def,
                    searchRadiusOverride, wholeMap, origin)
                .OfType<Apparel>()
                .Where(value => value.Wearer == null)
                .Where(value => PolicyAllows(pawn, value))
                .Where(value => CanUseByBiocode(pawn, value))
                .OrderByDescending(ApparelArmor)
                .ThenByDescending(ApparelComfort)
                .ThenByDescending(ThingQuality)
                .ThenBy(value => cache?.Cost(pawn, value) ?? PathCost(pawn, value));
            return FirstReachable(pawn, candidates);
        }

        public static Apparel? FindOutfitStandApparel(Pawn pawn, string defName,
            out Building_OutfitStand? stand, EquipmentSearchOrigin? origin = null)
        {
            stand = null;
            if (!ModsConfig.OdysseyActive || pawn?.Map == null)
            {
                return null;
            }
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null) return null;

            Apparel? best = null;
            foreach (Thing thing in pawn.Map.listerThings.AllThings)
            {
                if (!(thing is Building_OutfitStand candidateStand)
                    || !candidateStand.Spawned
                    || !((IApparelSource)candidateStand).ApparelSourceEnabled
                    || (origin != null && !origin.WholeMap
                        && !origin.Contains(candidateStand.InteractionCell.IsValid
                            ? candidateStand.InteractionCell
                            : candidateStand.Position))
                    || !pawn.CanReach(candidateStand, PathEndMode.InteractionCell,
                        Danger.Deadly)
                    // The wear driver reserves the stand, so a stand already in
                    // use by another pawn would fail every rebuild instantly.
                    || !pawn.CanReserve(candidateStand))
                {
                    continue;
                }
                foreach (Apparel apparel in (candidateStand.HeldItems?.OfType<Apparel>() ?? Enumerable.Empty<Apparel>()))
                {
                    if (apparel == null || apparel.Destroyed || apparel.def != def
                        || apparel.Wearer != null || !PolicyAllows(pawn, apparel)
                        || !CanUseByBiocode(pawn, apparel))
                    {
                        continue;
                    }
                    if (best == null
                        || ApparelComparer.Compare(apparel, best) > 0)
                    {
                        best = apparel;
                        stand = candidateStand;
                    }
                }
            }
            return best;
        }
        public static Apparel? FindInventoryApparel(Pawn pawn, string defName,
            ISet<int>? excluded = null)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || pawn?.inventory?.innerContainer == null)
            {
                return null;
            }
            return pawn.inventory.innerContainer.OfType<Apparel>()
                // Inventory content is already held by the pawn; the map
                // forbidden flag is irrelevant here and must not block wearing.
                .Where(value => PolicyAllows(pawn, value))
                .Where(value => CanUseByBiocode(pawn, value))
                .Where(value => excluded == null || !excluded.Contains(value.thingIDNumber))
                .OrderByDescending(ApparelArmor)
                .ThenByDescending(ApparelComfort)
                .ThenByDescending(ThingQuality)
                .ThenByDescending(ThingDurability)
                .FirstOrDefault(value => value.def == def);
        }

        public static ThingWithComps? FindInventoryEquipment(Pawn pawn, string defName,
            bool qualityFirst = false)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || pawn?.inventory?.innerContainer == null)
            {
                return null;
            }
            IEnumerable<ThingWithComps> candidates = pawn.inventory.innerContainer
                .OfType<ThingWithComps>()
                .Where(value => value.def == def && !value.Destroyed)
                .Where(value => CanEquipByBiocode(pawn, value));
            return qualityFirst
                ? candidates.OrderByDescending(ThingQuality)
                    .ThenByDescending(WeaponDps)
                    .ThenByDescending(WeaponAccuracy)
                    .ThenByDescending(WeaponPenetration)
                    .ThenByDescending(WeaponRange)
                    .FirstOrDefault()
                : candidates.OrderByDescending(WeaponDps)
                    .ThenByDescending(WeaponAccuracy)
                    .ThenByDescending(WeaponPenetration)
                    .ThenByDescending(WeaponRange)
                    .ThenByDescending(ThingQuality)
                    .ThenByDescending(ThingDurability)
                    .FirstOrDefault();
        }

        public static bool IsApparelAvailable(Pawn pawn, string defName,
            int? searchRadiusOverride, bool wholeMap, EquipmentSearchOrigin? origin = null)
        {
            if (pawn == null)
            {
                return false;
            }
            // A worn piece is available for planning: replacing it with a spare
            // is unnecessary, and falling back to it must not be a hole.
            if (pawn.apparel?.WornApparel?.Any(value => value?.def != null
                && string.Equals(value.def.defName, defName, StringComparison.Ordinal)) == true)
            {
                return true;
            }
            return FindInventoryApparel(pawn, defName) != null
                || FindAvailableApparel(pawn, defName, searchRadiusOverride, wholeMap, origin: origin) != null;
        }

        public static ThingWithComps? FindAvailableEquipment(
            Pawn pawn,
            string defName,
            int? searchRadiusOverride,
            bool wholeMap,
            PathCostCache? cache = null,
            bool qualityFirst = false,
            EquipmentSearchOrigin? origin = null)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || pawn.Map == null)
            {
                return null;
            }

            IEnumerable<ThingWithComps> candidates = GroundThings(pawn, def,
                    searchRadiusOverride, wholeMap, origin)
                .OfType<ThingWithComps>()
                .Where(value => CanEquipByBiocode(pawn, value));
            if (qualityFirst)
            {
                return candidates.OrderByDescending(ThingQuality)
                    .ThenByDescending(WeaponDps)
                    .ThenByDescending(WeaponAccuracy)
                    .ThenByDescending(WeaponPenetration)
                    .ThenByDescending(WeaponRange)
                    .ThenBy(value => cache?.Cost(pawn, value) ?? PathCost(pawn, value))
                    .FirstOrDefault(value => pawn.CanReach(value,
                        PathEndMode.ClosestTouch, Danger.Deadly));
            }
            return candidates.OrderByDescending(WeaponDps)
                .ThenByDescending(WeaponAccuracy)
                .ThenByDescending(WeaponPenetration)
                .ThenByDescending(WeaponRange)
                .ThenByDescending(ThingQuality)
                .ThenBy(value => cache?.Cost(pawn, value) ?? PathCost(pawn, value))
                .FirstOrDefault(value => pawn.CanReach(value,
                    PathEndMode.ClosestTouch, Danger.Deadly));
        }

        public static List<Thing> FindMapItemsForInventory(
            Pawn pawn,
            ThingDef def,
            int? searchRadiusOverride,
            bool wholeMap,
            PathCostCache? cache = null,
            EquipmentSearchOrigin? origin = null)
        {
            if (pawn.Map == null || pawn.inventory?.innerContainer == null)
            {
                return new List<Thing>();
            }

            return GroundThings(pawn, def, searchRadiusOverride, wholeMap, origin)
                .Where(value => value.stackCount > 0)
                .Where(value => CanUseByBiocode(pawn, value))
                .Where(value => pawn.inventory.innerContainer.CanAcceptAnyOf(value, true))
                .Where(value => pawn.CanReach(value, PathEndMode.ClosestTouch, Danger.Deadly))
                .OrderByDescending(InventoryArmor)
                .ThenByDescending(InventoryComfort)
                .ThenByDescending(ThingQuality)
                .ThenByDescending(InventoryDurability)
                .ThenByDescending(value => value.MarketValue)
                .ThenBy(value => cache?.Cost(pawn, value) ?? PathCost(pawn, value))
                .ToList();
        }

        private static IEnumerable<Thing> GroundThings(Pawn pawn, ThingDef def,
            int? searchRadiusOverride, bool wholeMap, EquipmentSearchOrigin? origin)
        {
            return pawn.Map.listerThings.ThingsOfDef(def)
                .Where(value => value.Spawned && !IsForbiddenForEquipment(value, pawn))
                .Where(value => InSearchArea(pawn, value, searchRadiusOverride, wholeMap, origin))
                .Where(value => pawn.CanReserve(value));
        }

        private static T? FirstReachable<T>(Pawn pawn, IEnumerable<T> candidates)
            where T : Thing
        {
            foreach (T candidate in candidates)
            {
                if (pawn.CanReach(candidate, PathEndMode.ClosestTouch, Danger.Deadly))
                {
                    return candidate;
                }
            }
            return null;
        }

        private static int ThingQuality(Thing thing)
        {
            return thing.TryGetQuality(out QualityCategory quality) ? (int)quality : 0;
        }


        private static float InventoryDurability(Thing thing)
        {
            return thing is Apparel || thing?.def?.IsWeapon == true
                ? ThingDurability(thing)
                : 0f;
        }

        private static float ThingDurability(Thing thing)
        {
            return thing != null && thing.def.useHitPoints && thing.MaxHitPoints > 0
                ? (float)thing.HitPoints / thing.MaxHitPoints : 0f;
        }

        internal static bool IsBetterWeapon(ThingWithComps candidate, ThingWithComps current)
        {
            return WeaponComparer.IsBetter(candidate, current);
        }

        private static float WeaponDps(ThingWithComps weapon) => WeaponComparer.Dps(weapon);

        private static float WeaponAccuracy(ThingWithComps weapon) => WeaponComparer.Accuracy(weapon);

        private static float WeaponPenetration(ThingWithComps weapon) => WeaponComparer.Penetration(weapon);

        private static float WeaponRange(ThingWithComps weapon) => WeaponComparer.Range(weapon);

        internal static float WeaponScore(ThingWithComps weapon) => WeaponComparer.Score(weapon);

        internal static bool ShouldReplaceApparel(Pawn pawn, Apparel current, Apparel candidate)
        {
            if (candidate == null) return false;
            if (current == null) return true;
            bool currentAllowed = PolicyAllows(pawn, current);
            bool candidateAllowed = PolicyAllows(pawn, candidate);
            if (currentAllowed != candidateAllowed) return !currentAllowed;
            if (!candidateAllowed) return false;
            int result = ApparelComparer.Compare(candidate, current);
            EquipmentDiagnostics.Log("[OrderedWork][ApparelCompare] current="
                + current.def.defName + " q=" + ApparelComparer.Quality(current)
                + " armor=" + ApparelComparer.Armor(current).ToString("0.###")
                + " comfort=" + ApparelComparer.Comfort(current).ToString("0.###")
                + " candidate=" + candidate.def.defName
                + " q=" + ApparelComparer.Quality(candidate)
                + " armor=" + ApparelComparer.Armor(candidate).ToString("0.###")
                + " comfort=" + ApparelComparer.Comfort(candidate).ToString("0.###")
                + " result=" + result);
            return result > 0;
        }

        private static float InventoryArmor(Thing thing) => ApparelComparer.InventoryArmor(thing);

        private static float InventoryComfort(Thing thing) => ApparelComparer.InventoryComfort(thing);

        private static float ApparelArmor(Apparel apparel) => ApparelComparer.Armor(apparel);

        private static float ApparelComfort(Apparel apparel) => ApparelComparer.Comfort(apparel);
        internal static float PathCost(Pawn pawn, Thing thing)
        {
            return pawn == null ? float.MaxValue : PathCost(pawn, thing, pawn.Position);
        }

        internal static float PathCost(Pawn pawn, Thing thing, IntVec3 from)
        {
            if (pawn?.Map == null || thing == null || !thing.Spawned
                || from == thing.Position)
            {
                return 0f;
            }
            PawnPath path = pawn.Map.pathFinder.FindPathNow(
                from, new LocalTargetInfo(thing), pawn, null,
                PathEndMode.ClosestTouch);
            try
            {
                return path.Found ? path.TotalCost : float.MaxValue;
            }
            finally
            {
                path.ReleaseToPool();
            }
        }

        private static bool IsForbiddenForEquipment(Thing thing, Pawn pawn)
        {
            return ForbidUtility.IsForbidden(thing, pawn?.Faction ?? Faction.OfPlayer);
        }

        internal static bool CanEquipByBiocode(Pawn pawn, ThingWithComps thing)
        {
            return CanUseByBiocode(pawn, thing);
        }

        internal static bool CanUseByBiocode(Pawn pawn, Thing thing)
        {
            CompBiocodable? biocode = thing?.TryGetComp<CompBiocodable>();
            return biocode == null || !biocode.Biocoded || biocode.CodedPawn == pawn;
        }

        internal static int CountUsableInventory(Pawn pawn, ThingDef def)
        {
            if (pawn?.inventory?.innerContainer == null || def == null)
            {
                return 0;
            }
            return pawn.inventory.innerContainer
                .Where(thing => thing?.def == def && CanUseByBiocode(pawn, thing))
                .Sum(thing => thing.stackCount);
        }

        private static bool PolicyAllows(Pawn pawn, Thing thing)
        {
            ApparelPolicy? policy = pawn?.outfits?.CurrentApparelPolicy;
            return policy?.filter == null || policy.filter.Allows(thing);
        }

        private static bool InSearchArea(Pawn pawn, Thing thing, int? searchRadiusOverride,
            bool wholeMap, EquipmentSearchOrigin? origin = null)
        {
            if (wholeMap || OrderedWorkMod.Settings == null)
            {
                return true;
            }

            int radius = origin?.Radius
                ?? searchRadiusOverride
                ?? OrderedWorkMod.Settings.equipmentSearchRadius;
            if (origin != null)
            {
                return origin.Contains(thing.Position);
            }
            return thing.Position.DistanceTo(SearchCenter(pawn)) <= radius;
        }

        private static IntVec3 SearchCenter(Pawn pawn)
        {
            Thing? target = pawn.CurJob?.targetA.Thing ?? pawn.CurJob?.targetB.Thing;
            return target is Building_WorkTable ? target.Position : pawn.Position;
        }
    }
}
