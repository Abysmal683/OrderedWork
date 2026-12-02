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
                .OrderByDescending(ThingQuality)
                .ThenByDescending(ApparelProtection)
                .ThenBy(value => value.Position.DistanceToSquared(pawn.Position));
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
                .OrderByDescending(ThingQuality)
                .ThenByDescending(ApparelProtection)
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
                .OrderByDescending(ThingQuality)
                .ThenByDescending(WeaponScore)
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
                .OrderByDescending(WeaponScore)
                .ThenByDescending(ThingQuality)
                .ThenBy(value => value.Position.DistanceToSquared(pawn.Position));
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
                .OrderByDescending(ThingQuality)
                .ThenByDescending(ThingDurability)
                .ThenByDescending(value => value.MarketValue)
                .ThenBy(value => value.Position.DistanceToSquared(pawn.Position))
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

        private static float ThingDurability(Thing thing)
        {
            return thing.def.useHitPoints && thing.MaxHitPoints > 0
                ? (float)thing.HitPoints / thing.MaxHitPoints
                : 0f;
        }

        internal static bool IsBetterWeapon(ThingWithComps candidate, ThingWithComps current)
        {
            float candidateScore = WeaponScore(candidate);
            float currentScore = WeaponScore(current);
            if (!Mathf.Approximately(candidateScore, currentScore))
            {
                return candidateScore > currentScore;
            }
            int candidateQuality = ThingQuality(candidate);
            int currentQuality = ThingQuality(current);
            return candidateQuality > currentQuality;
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
                + " p=" + ApparelProtection(current).ToString("0.###")
                + " candidate=" + candidate.def.defName
                + " q=" + ThingQuality(candidate)
                + " p=" + ApparelProtection(candidate).ToString("0.###")
                + " result=" + result);
            return result > 0;
        }

        internal static int CompareApparel(Apparel left, Apparel right)
        {
            // Quality is the primary signal for copies of the same Def. A
            // masterwork piece must not displace a legendary one merely because
            // its material raises raw protection.
            int quality = ThingQuality(left).CompareTo(ThingQuality(right));
            return quality != 0 ? quality
                : ApparelProtection(left).CompareTo(ApparelProtection(right));
        }

        private static float ApparelProtection(Apparel apparel)
        {
            return (apparel.GetStatValue(StatDefOf.ArmorRating_Sharp)
                + apparel.GetStatValue(StatDefOf.ArmorRating_Blunt)
                + apparel.GetStatValue(StatDefOf.ArmorRating_Heat)) / 3f;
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
