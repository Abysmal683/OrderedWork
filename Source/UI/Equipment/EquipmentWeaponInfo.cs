using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OrderedWork.Localization;
using RimWorld;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>
    /// Single source for weapon/tool combat lines and tooltips. It reads defs only
    /// and never creates a Thing, so UniqueWeapon comps cannot spawn pawns.
    /// </summary>
    internal static class EquipmentWeaponInfo
    {
        public static string Tooltip(string defName, string? action = null)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                return defName;
            }

            StringBuilder text = new StringBuilder();
            text.AppendLine(def.LabelCap);
            if (!string.IsNullOrWhiteSpace(def.description))
            {
                text.AppendLine();
                text.AppendLine(def.description);
            }

            List<string> lines = Lines(def);
            if (lines.Count > 0)
            {
                text.AppendLine();
                text.AppendLine(string.Join("\n", lines));
            }

            if (!string.IsNullOrWhiteSpace(action))
            {
                text.AppendLine();
                text.Append(action);
            }
            return text.ToString();
        }

        public static List<string> Lines(ThingDef def)
        {
            List<string> lines = new List<string>();
            VerbProperties? ranged = def.Verbs?.FirstOrDefault(verb => verb != null && verb.Ranged);
            if (ranged != null)
            {
                lines.Add(T("OrderedWork.Equipment.Editor.WeaponRanged", "Ranged"));
                lines.Add(T("OrderedWork.Equipment.Editor.WeaponRange", "Range ") + ranged.range.ToString("0.#")
                    + " · " + T("OrderedWork.Equipment.Editor.WeaponWarmup", "Warmup ")
                    + ranged.warmupTime.ToString("0.00") + "s · "
                    + T("OrderedWork.Equipment.Editor.WeaponCooldown", "Cooldown ")
                    + ranged.defaultCooldownTime.ToString("0.00") + "s");
                lines.Add(T("OrderedWork.Equipment.Editor.WeaponBurst", "Burst ") + ranged.burstShotCount
                    + " / " + (ranged.ticksBetweenBurstShots / 60f).ToString("0.00") + "s");
                ProjectileProperties? projectile = ranged.defaultProjectile?.projectile;
                if (projectile != null && projectile.damageDef != null)
                {
                    Thing? weapon = null;
                    lines.Add(T("OrderedWork.Equipment.Editor.WeaponDamage", "Damage ")
                        + projectile.GetDamageAmount(weapon!, null) + " · "
                        + T("OrderedWork.Equipment.Editor.WeaponPenetration", "Penetration ")
                        + projectile.GetArmorPenetration(null).ToStringPercent() + " · "
                        + (projectile.damageDef?.LabelCap.ToString() ?? ""));
                }
                lines.Add(T("OrderedWork.Equipment.Editor.WeaponAccuracy", "Accuracy T ")
                    + ranged.accuracyTouch.ToStringPercent() + " · S " + ranged.accuracyShort.ToStringPercent()
                    + " · M " + ranged.accuracyMedium.ToStringPercent() + " · L " + ranged.accuracyLong.ToStringPercent());
            }

            if (def.tools != null)
            {
                foreach (Tool tool in def.tools)
                {
                    lines.Add(T("OrderedWork.Equipment.Editor.WeaponMelee", "Melee ") + tool.LabelCap
                        + " · " + T("OrderedWork.Equipment.Editor.WeaponDamage", "Damage ") + tool.power.ToString("0.#")
                        + " · " + T("OrderedWork.Equipment.Editor.WeaponPenetration", "Penetration ")
                        + tool.armorPenetration.ToStringPercent() + " · "
                        + T("OrderedWork.Equipment.Editor.WeaponCooldown", "Cooldown ")
                        + tool.cooldownTime.ToString("0.00") + "s");
                }
            }
            return lines;
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}
