using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>Purpose-aware apparel ordering. Same Def only.</summary>
    internal static class ApparelComparer
    {
        internal static int Compare(Apparel left, Apparel right)
        {
            int armor = Armor(left).CompareTo(Armor(right));
            if (armor != 0)
            {
                return armor;
            }
            int comfort = Comfort(left).CompareTo(Comfort(right));
            if (comfort != 0)
            {
                return comfort;
            }
            int usable = (Usable(left) ? 1 : 0).CompareTo(Usable(right) ? 1 : 0);
            if (usable != 0)
            {
                return usable;
            }
            return Quality(left).CompareTo(Quality(right));
        }

        internal static bool Usable(Apparel apparel)
        {
            return apparel != null && !apparel.Destroyed && apparel.HitPoints > 0;
        }

        internal static float Armor(Apparel apparel)
        {
            return apparel?.def == null ? 0f
                : apparel.GetStatValue(StatDefOf.ArmorRating_Sharp)
                + apparel.GetStatValue(StatDefOf.ArmorRating_Blunt)
                + apparel.GetStatValue(StatDefOf.ArmorRating_Heat);
        }

        internal static float Comfort(Apparel apparel)
        {
            return apparel?.def == null ? 0f
                : apparel.GetStatValue(StatDefOf.Insulation_Cold)
                + apparel.GetStatValue(StatDefOf.Insulation_Heat);
        }

        internal static float InventoryArmor(Thing thing)
        {
            return thing is Apparel apparel ? Armor(apparel) : 0f;
        }

        internal static float InventoryComfort(Thing thing)
        {
            return thing is Apparel apparel ? Comfort(apparel) : 0f;
        }

        internal static int Quality(Thing? thing)
        {
            return thing != null && thing.TryGetQuality(out QualityCategory quality)
                ? (int)quality : 0;
        }
    }

    /// <summary>Purpose-aware weapon ordering. Same Def only.</summary>
    internal static class WeaponComparer
    {
        internal static bool IsBetter(ThingWithComps candidate, ThingWithComps current)
        {
            int dps = Dps(candidate).CompareTo(Dps(current));
            if (dps != 0) return dps > 0;
            int accuracy = Accuracy(candidate).CompareTo(Accuracy(current));
            if (accuracy != 0) return accuracy > 0;
            int penetration = Penetration(candidate).CompareTo(Penetration(current));
            if (penetration != 0) return penetration > 0;
            int range = Range(candidate).CompareTo(Range(current));
            if (range != 0) return range > 0;
            return ApparelComparer.Quality(candidate) > ApparelComparer.Quality(current);
        }

        internal static float Dps(ThingWithComps weapon)
        {
            if (weapon?.def == null)
            {
                return 0f;
            }
            if (weapon.def.IsMeleeWeapon)
            {
                return Score(weapon);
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

        internal static float Accuracy(ThingWithComps weapon)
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

        internal static float Penetration(ThingWithComps weapon)
        {
            if (weapon?.def == null || weapon.def.IsMeleeWeapon)
            {
                return 0f;
            }
            ProjectileProperties? projectile = weapon.def.Verbs?
                .Select(verb => verb?.defaultProjectile?.projectile)
                .FirstOrDefault(value => value != null);
            if (projectile == null)
            {
                return 0f;
            }
            float penetration = projectile.GetArmorPenetration(weapon);
            if (penetration <= 0f)
            {
                penetration = projectile.GetArmorPenetration(null);
            }
            if (penetration <= 0f)
            {
                penetration = projectile.GetDamageAmount(weapon) * 0.015f;
            }
            return Mathf.Max(0f, penetration);
        }

        internal static float MeleeToolPenetration(Tool? tool)
        {
            if (tool == null)
            {
                return 0f;
            }
            return tool.armorPenetration >= 0f
                ? tool.armorPenetration
                : tool.power * VerbProperties.DefaultArmorPenetrationPerDamage;
        }

        internal static float Range(ThingWithComps weapon)
        {
            if (weapon?.def == null || weapon.def.IsMeleeWeapon)
            {
                return 0f;
            }
            VerbProperties? ranged = weapon.def.Verbs?
                .FirstOrDefault(verb => verb?.defaultProjectile?.projectile != null);
            return ranged == null
                ? 0f
                : ranged.range * weapon.GetStatValue(
                    StatDefOf.RangedWeapon_RangeMultiplier, true);
        }

        internal static float Score(ThingWithComps weapon)
        {
            if (weapon?.def == null) return 0f;
            if (weapon.def.IsMeleeWeapon)
            {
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
                    if (tool == null || tool.cooldownTime <= 0f) continue;
                    bool isBlunt = tool.capacities != null
                        && tool.capacities.Any(capacity => capacity != null
                            && string.Equals(capacity.defName, "Blunt",
                                StringComparison.Ordinal));
                    total += (tool.power * quality * (isBlunt ? blunt : sharp))
                        / (tool.cooldownTime * cooldownMultiplier);
                    count++;
                }
                return count > 0 ? total / count : 0f;
            }
            return Dps(weapon) * Mathf.Clamp01(Accuracy(weapon))
                * Penetration(weapon) * Range(weapon);
        }
    }
}
