using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
        private static string QualityLabel(Thing? thing)
        {
            return thing != null && thing.TryGetQuality(out QualityCategory quality)
                ? QualityUtility.GetLabel(quality).CapitalizeFirst()
                : "—";
        }

        private static string ApparelDetails(Apparel apparel)
        {
            return ThingDetails(apparel);
        }

        private static string ThingDetails(Thing thing)
        {
            List<string> parts = new List<string>();
            if (thing.TryGetQuality(out QualityCategory quality))
            {
                parts.Add(QualityUtility.GetLabel(quality).CapitalizeFirst());
            }
            if (thing.Stuff != null)
            {
                parts.Add(thing.Stuff.LabelCap.ToString());
            }
            if (thing is Apparel apparel)
            {
                parts.Add("Armor S " + apparel.GetStatValue(StatDefOf.ArmorRating_Sharp)
                    .ToString("0.###"));
                parts.Add("B " + apparel.GetStatValue(StatDefOf.ArmorRating_Blunt)
                    .ToString("0.###"));
                parts.Add("H " + apparel.GetStatValue(StatDefOf.ArmorRating_Heat)
                    .ToString("0.###"));
                parts.Add("Comfort " + ApparelComparer.Comfort(apparel).ToString("0.0"));
            }
            if (thing is ThingWithComps weapon && weapon.def.IsRangedWeapon)
            {
                ProjectileProperties? projectile = RangedProjectile(weapon.def);
                parts.Add("DPS " + WeaponComparer.Dps(weapon).ToString("0.0"));
                parts.Add("Acc T " + weapon.GetStatValue(StatDefOf.AccuracyTouch)
                    .ToStringPercent()
                    + " · S " + weapon.GetStatValue(StatDefOf.AccuracyShort).ToStringPercent()
                    + " · M " + weapon.GetStatValue(StatDefOf.AccuracyMedium).ToStringPercent()
                    + " · L " + weapon.GetStatValue(StatDefOf.AccuracyLong).ToStringPercent());
                if (projectile != null)
                {
                    parts.Add("Dmg " + projectile.GetDamageAmount(weapon, null)
                        + " (" + (projectile.damageDef?.LabelCap.ToString() ?? "—") + ")");
                }
                parts.Add(T("OrderedWork.Equipment.WeaponRangedArmorPen", "Blindaje")
                    + " " + WeaponComparer.Penetration(weapon).ToStringPercent());
                parts.Add(T("OrderedWork.Equipment.WeaponWarmup", "Warmup")
                    + " " + RangedWarmup(weapon).ToString("0.00") + "s");
                parts.Add(T("OrderedWork.Equipment.WeaponCooldown", "Cooldown")
                    + " " + weapon.GetStatValue(StatDefOf.RangedWeapon_Cooldown, true)
                        .ToString("0.00") + "s");
                parts.Add(T("OrderedWork.Equipment.WeaponRange", "Range")
                    + " " + WeaponComparer.Range(weapon).ToString("0.0"));
            }
            else if (thing is ThingWithComps melee && melee.def.IsMeleeWeapon)
            {
                parts.Add("DPS " + WeaponComparer.Dps(melee).ToString("0.0"));
            }
            AddMeleeToolParts(parts, thing.def);
            if (thing.def.useHitPoints && thing.MaxHitPoints > 0)
            {
                parts.Add(thing.HitPoints + "/" + thing.MaxHitPoints);
            }
            string biocode = BiocodedLine(thing);
            if (!string.IsNullOrEmpty(biocode))
            {
                parts.Add(biocode);
            }
            return string.Join(" · ", parts);
        }

        private static string BiocodedLine(Thing? thing)
        {
            CompBiocodable? biocode = thing?.TryGetComp<CompBiocodable>();
            if (biocode?.Biocoded != true)
            {
                return "";
            }
            return T("OrderedWork.Equipment.Biocoded", "Biocoded")
                + ": " + (biocode.CodedPawnLabel ?? "?");
        }

        private string BiocodedForDef(ThingDef? def)
        {
            if (def == null || pawn == null)
            {
                return "";
            }
            List<string> labels = new List<string>();
            if (pawn.equipment?.Primary?.def == def)
            {
                string primary = BiocodedLine(pawn.equipment.Primary);
                if (!string.IsNullOrEmpty(primary))
                {
                    labels.Add(primary);
                }
            }
            foreach (Thing thing in pawn.inventory?.innerContainer
                ?? Enumerable.Empty<Thing>())
            {
                if (thing?.def != def)
                {
                    continue;
                }
                string line = BiocodedLine(thing);
                if (!string.IsNullOrEmpty(line) && !labels.Contains(line))
                {
                    labels.Add(line);
                }
            }
            return labels.Count == 0 ? "" : "\n" + string.Join("\n", labels);
        }

        private static float RangedWarmup(ThingWithComps weapon)
        {
            VerbProperties? ranged = weapon?.def?.Verbs?
                .FirstOrDefault(verb => verb?.defaultProjectile?.projectile != null);
            return ranged == null
                ? 0f
                : ranged.warmupTime * (weapon?.GetStatValue(
                    StatDefOf.RangedWeapon_WarmupMultiplier, true) ?? 1f);
        }

        private static VerbProperties? RangedVerb(ThingDef def)
        {
            return def?.Verbs?.FirstOrDefault(verb =>
                verb?.defaultProjectile?.projectile != null);
        }

        private static ProjectileProperties? RangedProjectile(ThingDef def)
        {
            return def?.Verbs?.Select(verb => verb?.defaultProjectile?.projectile)
                .FirstOrDefault(value => value != null);
        }

        private static void AddMeleeToolParts(List<string> parts, ThingDef def)
        {
            if (def?.tools == null)
            {
                return;
            }
            foreach (Tool tool in def.tools)
            {
                string capacities = string.Join("/", tool.capacities
                    .Select(capacity => capacity.LabelCap.ToString()));
                parts.Add(T("OrderedWork.Equipment.WeaponCaC", "CaC") + " " + tool.LabelCap
                    + " " + tool.power.ToString("0.#") + " (" + capacities + ")");
                parts.Add(T("OrderedWork.Equipment.WeaponCaCArmorPen", "Pen. CaC") + " "
                    + WeaponComparer.MeleeToolPenetration(tool).ToStringPercent());
            }
        }

        private static string SummarySectionLabel(string section)
        {
            return section switch
            {
                "General" => T("OrderedWork.Equipment.Metadata.Section.General", "General benefits"),
                "Features" => T("OrderedWork.Equipment.Metadata.Section.Features", "Features"),
                "Body" => T("OrderedWork.Equipment.Metadata.Section.Body", "Body parts"),
                _ => section
            };
        }

        private string SelectedCellsLabel()
        {
            if (selectedPawnCells.Count == 0)
            {
                return T("OrderedWork.Equipment.AllCells", "All cells");
            }
            if (selectedPawnCells.Count == 1)
            {
                return CellName(selectedPawnCells.First());
            }
            return string.Format(T("OrderedWork.Equipment.CellCount", "{0} cells"),
                selectedPawnCells.Count);
        }

        private static string TabFor(ApparelSlotKey cell)
        {
            return cell.ApparelLayerDefName switch
            {
                "OnSkin" => "OnSkin",
                "Middle" => "Middle",
                "Shell" => "Shell",
                "Belt" => "Belt",
                "Overhead" => "Overhead",
                "EyeCover" => "EyeCover",
                _ => "Other"
            };
        }

        private static int LayerOrder(string layerDefName)
        {
            return layerDefName switch
            {
                "OnSkin" => 0,
                "Middle" => 1,
                "Shell" => 2,
                "Belt" => 3,
                "Overhead" => 4,
                "EyeCover" => 5,
                _ => 100
            };
        }

        private static string TabLabel(string id)
        {
            return T("OrderedWork.Equipment.Tabs." + id, LayerLabel(id));
        }

        private static string CellName(ApparelSlotKey cell)
        {
            return RowLabel(cell.BodyPartGroupDefName) + " · " + LayerLabel(cell.ApparelLayerDefName);
        }

        private static string RowLabel(string defName)
        {
            BodyPartGroupDef? def = DefDatabase<BodyPartGroupDef>.GetNamedSilentFail(defName);
            return def != null ? def.LabelCap.ToString() : defName;
        }

        private static string LayerLabel(string defName)
        {
            ApparelLayerDef? def = DefDatabase<ApparelLayerDef>.GetNamedSilentFail(defName);
            return def != null ? def.LabelCap.ToString() : defName;
        }

        private static string DefLabel(string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return def != null ? def.LabelCap.ToString() : defName;
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}
