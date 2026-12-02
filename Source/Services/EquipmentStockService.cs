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
            bool wholeMap)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || pawn.Map == null)
            {
                return null;
            }

            IEnumerable<Apparel> candidates = GroundThings(pawn, def,
                    searchRadiusOverride, wholeMap)
                .OfType<Apparel>()
                .Where(value => value.Wearer == null)
                .Where(value => PolicyAllows(pawn, value))
                .OrderByDescending(ApparelArmor)
                .ThenByDescending(ApparelComfort)
                .ThenByDescending(ThingQuality)
                .ThenBy(value => PathCost(pawn, value));
            return FirstReachable(pawn, candidates);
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
                .Where(value => excluded == null || !excluded.Contains(value.thingIDNumber))
                .OrderByDescending(ApparelArmor)
                .ThenByDescending(ApparelComfort)
                .ThenByDescending(ThingQuality)
                .ThenByDescending(ThingDurability)
                .FirstOrDefault(value => value.def == def);
        }

        public static ThingWithComps? FindInventoryEquipment(Pawn pawn, string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || pawn?.inventory?.innerContainer == null)
            {
                return null;
            }
            return pawn.inventory.innerContainer.OfType<ThingWithComps>()
                .Where(value => value.def == def && !value.Destroyed)
                .Where(value => CanEquipByBiocode(pawn, value))
                .OrderByDescending(WeaponDps)
                .ThenByDescending(WeaponAccuracy)
                .ThenByDescending(WeaponPenetration)
                .ThenByDescending(WeaponRange)
                .ThenByDescending(ThingQuality)
                .ThenByDescending(ThingDurability)
                .FirstOrDefault();
        }

        public static bool IsApparelAvailable(Pawn pawn, string defName,
            int? searchRadiusOverride, bool wholeMap)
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
                || FindAvailableApparel(pawn, defName, searchRadiusOverride, wholeMap) != null;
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

            IEnumerable<ThingWithComps> candidates = GroundThings(pawn, def,
                    searchRadiusOverride, wholeMap)
                .OfType<ThingWithComps>()
                .Where(value => CanEquipByBiocode(pawn, value))
                .OrderByDescending(WeaponDps)
                .ThenByDescending(WeaponAccuracy)
                .ThenByDescending(WeaponPenetration)
                .ThenByDescending(WeaponRange)
                .ThenByDescending(ThingQuality)
                .ThenBy(value => PathCost(pawn, value));
            return FirstReachable(pawn, candidates);
        }

        public static List<Thing> FindMapItemsForInventory(
            Pawn pawn,
            ThingDef def,
            int? searchRadiusOverride,
            bool wholeMap)
        {
            if (pawn.Map == null || pawn.inventory?.innerContainer == null)
            {
                return new List<Thing>();
            }

            return GroundThings(pawn, def, searchRadiusOverride, wholeMap)
                .Where(value => value.stackCount > 0)
                .Where(value => pawn.inventory.innerContainer.CanAcceptAnyOf(value, true))
                .Where(value => pawn.CanReach(value, PathEndMode.ClosestTouch, Danger.Deadly))
                .OrderByDescending(InventoryArmor)
                .ThenByDescending(InventoryComfort)
                .ThenByDescending(ThingQuality)
                .ThenByDescending(InventoryDurability)
                .ThenByDescending(value => value.MarketValue)
                .ThenBy(value => PathCost(pawn, value))
                .ToList();
        }

        private static IEnumerable<Thing> GroundThings(Pawn pawn, ThingDef def,
            int? searchRadiusOverride, bool wholeMap)
        {
            return pawn.Map.listerThings.ThingsOfDef(def)
                .Where(value => value.Spawned && !IsForbiddenForEquipment(value, pawn))
                .Where(value => InSearchArea(pawn, value, searchRadiusOverride, wholeMap))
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
            int dps = WeaponDps(candidate).CompareTo(WeaponDps(current));
            if (dps != 0)
            {
                return dps > 0;
            }
            int accuracy = WeaponAccuracy(candidate).CompareTo(WeaponAccuracy(current));
            if (accuracy != 0)
            {
                return accuracy > 0;
            }
            int penetration = WeaponPenetration(candidate).CompareTo(
                WeaponPenetration(current));
            if (penetration != 0)
            {
                return penetration > 0;
            }
            int range = WeaponRange(candidate).CompareTo(WeaponRange(current));
            if (range != 0)
            {
                return range > 0;
            }
            return ThingQuality(candidate) > ThingQuality(current);
        }

        private static float WeaponDps(ThingWithComps weapon)
        {
            if (weapon?.def == null)
            {
                return 0f;
            }
            if (weapon.def.IsMeleeWeapon)
            {
                return WeaponScore(weapon);
            }
            if (!weapon.def.IsRangedWeapon || weapon.def.Verbs == null
                || weapon.def.Verbs.Count == 0)
            {
                return 0f;
            }
            VerbProperties verb = weapon.def.Verbs[0];
            float damage = weapon.GetStatValue(
                StatDefOf.RangedWeapon_DamageMultiplier, true)
                * Mathf.Max(1, verb.burstShotCount);
            float warmup = Mathf.Max(0.01f, verb.warmupTime
                * weapon.GetStatValue(StatDefOf.RangedWeapon_WarmupMultiplier, true));
            float cooldown = Mathf.Max(0.01f,
                weapon.GetStatValue(StatDefOf.RangedWeapon_Cooldown, true));
            return damage / (warmup + cooldown);
        }

        private static float WeaponAccuracy(ThingWithComps weapon)
        {
            if (weapon?.def == null || weapon.def.IsMeleeWeapon)
            {
                return 1f;
            }
            return (weapon.GetStatValue(StatDefOf.AccuracyTouch, true)
                + weapon.GetStatValue(StatDefOf.AccuracyShort, true)
                + weapon.GetStatValue(StatDefOf.AccuracyMedium, true)
                + weapon.GetStatValue(StatDefOf.AccuracyLong, true)) / 4f;
        }

        private static float WeaponPenetration(ThingWithComps weapon)
        {
            return weapon?.def == null || weapon.def.IsMeleeWeapon ? 0f
                : Mathf.Max(0.01f,
                    weapon.GetStatValue(
                        StatDefOf.RangedWeapon_ArmorPenetrationMultiplier, true));
        }

        private static float WeaponRange(ThingWithComps weapon)
        {
            return weapon?.def == null || weapon.def.IsMeleeWeapon ? 0f
                : Mathf.Max(0.01f,
                    weapon.GetStatValue(StatDefOf.RangedWeapon_RangeMultiplier, true));
        }

        internal static float WeaponScore(ThingWithComps weapon)
        {
            if (weapon?.def == null)
            {
                return 0f;
            }
            if (weapon.def.IsMeleeWeapon)
            {
                // MeleeWeapon_AverageDPS changes with the current holder context;
                // copies must be compared from the weapon's own Def/stuff/quality.
                float quality = weapon.GetStatValue(
                    StatDefOf.MeleeWeapon_DamageMultiplier, true);
                float sharp = weapon.GetStatValue(StatDefOf.SharpDamageMultiplier, true);
                float blunt = weapon.GetStatValue(StatDefOf.BluntDamageMultiplier, true);
                float cooldownMultiplier = weapon.GetStatValue(
                    StatDefOf.MeleeWeapon_CooldownMultiplier, true);
                float total = 0f;
                int count = 0;
                foreach (Tool tool in weapon.def.tools ?? new List<Tool>())
                {
                    if (tool == null || tool.cooldownTime <= 0f)
                    {
                        continue;
                    }
                    bool isBlunt = tool.capacities != null
                        && tool.capacities.Any(capacity => capacity != null
                            && string.Equals(capacity.defName, "Blunt",
                                StringComparison.Ordinal));
                    float toolDamage = tool.power * quality * (isBlunt ? blunt : sharp);
                    total += toolDamage / (tool.cooldownTime * cooldownMultiplier);
                    count++;
                }
                return count > 0 ? total / count : 0f;
            }
            if (!weapon.def.IsRangedWeapon || weapon.def.Verbs == null
                || weapon.def.Verbs.Count == 0)
            {
                return 0f;
            }

            VerbProperties verb = weapon.def.Verbs[0];
            // Base damage and burst count are constants for the same weapon Def;
            // quality/material change the multiplier, accuracy and timing.
            float damage = weapon.GetStatValue(
                StatDefOf.RangedWeapon_DamageMultiplier, true)
                * Mathf.Max(1, verb.burstShotCount);
            float warmup = Mathf.Max(0.01f, verb.warmupTime
                * weapon.GetStatValue(StatDefOf.RangedWeapon_WarmupMultiplier, true));
            float cooldown = Mathf.Max(0.01f,
                weapon.GetStatValue(StatDefOf.RangedWeapon_Cooldown, true));
            float accuracy = (weapon.GetStatValue(StatDefOf.AccuracyTouch, true)
                + weapon.GetStatValue(StatDefOf.AccuracyShort, true)
                + weapon.GetStatValue(StatDefOf.AccuracyMedium, true)
                + weapon.GetStatValue(StatDefOf.AccuracyLong, true)) / 4f;
            float penetration = Mathf.Max(0.01f,
                weapon.GetStatValue(StatDefOf.RangedWeapon_ArmorPenetrationMultiplier, true));
            float range = Mathf.Max(0.01f,
                weapon.GetStatValue(StatDefOf.RangedWeapon_RangeMultiplier, true));
            return damage * Mathf.Clamp01(accuracy) * penetration * range
                / (warmup + cooldown);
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
            int result = CompareApparel(candidate, current);
            Log.Message("[OrderedWork][ApparelCompare] current="
                + current.def.defName + " q=" + ThingQuality(current)
                + " armor=" + ApparelArmor(current).ToString("0.###")
                + " comfort=" + ApparelComfort(current).ToString("0.###")
                + " candidate=" + candidate.def.defName
                + " q=" + ThingQuality(candidate)
                + " armor=" + ApparelArmor(candidate).ToString("0.###")
                + " comfort=" + ApparelComfort(candidate).ToString("0.###")
                + " result=" + result);
            return result > 0;
        }

        internal static int CompareApparel(Apparel left, Apparel right)
        {
            // Purpose order: protection first, then comfort/insulation. These
            // are separate purposes; a large insulation value must not compensate
            // for weaker armor.
            int armor = ApparelArmor(left).CompareTo(ApparelArmor(right));
            if (armor != 0)
            {
                return armor;
            }
            int comfort = ApparelComfort(left).CompareTo(ApparelComfort(right));
            if (comfort != 0)
            {
                return comfort;
            }
            // Durability is a hard floor, not a quality ladder: a wearable piece
            // is not better merely because it has more unused hit points.
            int usable = (ApparelUsable(left) ? 1 : 0).CompareTo(
                ApparelUsable(right) ? 1 : 0);
            if (usable != 0)
            {
                return usable;
            }
            return ThingQuality(left).CompareTo(ThingQuality(right));
        }

        private static float InventoryArmor(Thing thing)
        {
            return thing is Apparel apparel ? ApparelArmor(apparel) : 0f;
        }

        private static float InventoryComfort(Thing thing)
        {
            return thing is Apparel apparel ? ApparelComfort(apparel) : 0f;
        }

        private static bool ApparelUsable(Apparel apparel)
        {
            return apparel != null && !apparel.Destroyed && apparel.HitPoints > 0;
        }

        private static float ApparelArmor(Apparel apparel)
        {
            return apparel?.def == null ? 0f
                : apparel.GetStatValue(StatDefOf.ArmorRating_Sharp)
                + apparel.GetStatValue(StatDefOf.ArmorRating_Blunt)
                + apparel.GetStatValue(StatDefOf.ArmorRating_Heat);
        }

        private static float ApparelComfort(Apparel apparel)
        {
            return apparel?.def == null ? 0f
                : apparel.GetStatValue(StatDefOf.Insulation_Cold)
                + apparel.GetStatValue(StatDefOf.Insulation_Heat);
        }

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
            CompBiocodable? biocode = thing.TryGetComp<CompBiocodable>();
            return biocode == null || !biocode.Biocoded || biocode.CodedPawn == pawn;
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
