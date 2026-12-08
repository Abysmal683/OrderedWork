using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OrderedWork.Localization;
using OrderedWork.Services;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>
    /// Builds the equipment detail sections from stat categories. It reads defs and
    /// StatRequests only, so weapons never need a Thing and UniqueWeapon comps cannot spawn.
    /// It is also the single source for the compact weapon/tool lines and tooltip.
    /// </summary>
    internal static class EquipmentItemDetails
    {
        internal sealed class Section
        {
            public string Title = "";
            public List<Line> Lines = new List<Line>();
        }

        internal sealed class Line
        {
            public string Label = "";
            public string Value = "";
            public string Tooltip = "";
            public int Priority;
        }

        public static string WeaponTooltip(string defName, string? action = null)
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

            List<string> lines = WeaponLines(def);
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

        public static List<string> WeaponLines(ThingDef def)
        {
            List<string> lines = new List<string>();
            VerbProperties? ranged = def.Verbs?.FirstOrDefault(verb =>
                verb?.defaultProjectile?.projectile != null);
            if (ranged != null)
            {
                lines.Add(T("OrderedWork.Equipment.Editor.WeaponRanged", "Ranged"));
                float rangeMultiplier = def.GetStatValueAbstract(
                    StatDefOf.RangedWeapon_RangeMultiplier);
                lines.Add(T("OrderedWork.Equipment.Editor.WeaponRange", "Range ")
                    + (ranged.range * rangeMultiplier).ToString("0.#")
                    + " · " + T("OrderedWork.Equipment.Editor.WeaponWarmup", "Warmup ")
                    + (ranged.warmupTime * def.GetStatValueAbstract(
                        StatDefOf.RangedWeapon_WarmupMultiplier)).ToString("0.00") + "s · "
                    + T("OrderedWork.Equipment.Editor.WeaponCooldown", "Cooldown ")
                    + def.GetStatValueAbstract(StatDefOf.RangedWeapon_Cooldown)
                        .ToString("0.00") + "s");
                lines.Add(T("OrderedWork.Equipment.Editor.WeaponBurst", "Burst ") + ranged.burstShotCount
                    + " / " + (ranged.ticksBetweenBurstShots / 60f).ToString("0.00") + "s");
                ProjectileProperties? projectile = ranged.defaultProjectile?.projectile;
                if (projectile != null && projectile.damageDef != null)
                {
                    lines.Add(T("OrderedWork.Equipment.Editor.WeaponDamage", "Damage ")
                        + projectile.GetDamageAmount(null, null) + " ("
                        + (projectile.damageDef?.LabelCap.ToString() ?? "—") + ") · "
                        + T("OrderedWork.Equipment.WeaponRangedArmorPen", "Blindaje") + " "
                        + PreviewPenetration(projectile).ToStringPercent());
                }
                lines.Add(T("OrderedWork.Equipment.Editor.WeaponAccuracy", "Accuracy T ")
                    + def.GetStatValueAbstract(StatDefOf.AccuracyTouch).ToStringPercent()
                    + " · S " + def.GetStatValueAbstract(StatDefOf.AccuracyShort).ToStringPercent()
                    + " · M " + def.GetStatValueAbstract(StatDefOf.AccuracyMedium).ToStringPercent()
                    + " · L " + def.GetStatValueAbstract(StatDefOf.AccuracyLong).ToStringPercent());
            }

            if (def.tools != null)
            {
                foreach (Tool tool in def.tools)
                {
                    string capacities = string.Join("/", tool.capacities
                        .Select(capacity => capacity.LabelCap.ToString()));
                    lines.Add(T("OrderedWork.Equipment.Editor.WeaponMelee", "Melee ")
                        + tool.LabelCap + " (" + capacities + ")"
                        + " · " + T("OrderedWork.Equipment.Editor.WeaponDamage", "Damage ")
                        + tool.power.ToString("0.#")
                        + " · " + T("OrderedWork.Equipment.WeaponCaCArmorPen", "Pen. CaC") + " "
                        + WeaponComparer.MeleeToolPenetration(tool).ToStringPercent() + " · "
                        + T("OrderedWork.Equipment.Editor.WeaponCooldown", "Cooldown ")
                        + tool.cooldownTime.ToString("0.00") + "s");
                }
            }
            return lines;
        }

        public static List<Section> Build(ThingDef def, ThingDef? stuff, QualityCategory quality)
        {
            List<Section> sections = new List<Section>();
            if (def == null)
            {
                return sections;
            }

            List<StatCategoryDef> order = CategoryOrder(def);
            Dictionary<StatCategoryDef, Section> map = new Dictionary<StatCategoryDef, Section>();
            foreach (StatCategoryDef category in order)
            {
                map[category] = new Section { Title = category.LabelCap.ToString() };
            }

            ThingDef? effectiveStuff = def.MadeFromStuff ? stuff : null;
            StatRequest request = StatRequest.For(def, effectiveStuff, quality);
            AddCustomLines(map, order, def, quality, effectiveStuff);

            foreach (StatDef stat in DefDatabase<StatDef>.AllDefs)
            {
                if (stat?.category == null || !map.TryGetValue(stat.category, out Section? section) || section == null)
                {
                    continue;
                }
                if (!stat.Worker.ShouldShowFor(request))
                {
                    continue;
                }

                StatDrawEntry entry = new StatDrawEntry(stat.category, stat, stat.Worker.GetValue(request), request);
                if (!entry.ShouldDisplay())
                {
                    continue;
                }
                section.Lines.Add(new Line
                {
                    Label = entry.LabelCap,
                    Value = entry.ValueString,
                    Tooltip = stat.description,
                    Priority = entry.DisplayPriorityWithinCategory
                });
            }

            foreach (StatDrawEntry special in def.SpecialDisplayStats(request))
            {
                if (special?.category == null
                    || !map.TryGetValue(special.category, out Section? specialSection)
                    || specialSection == null)
                {
                    continue;
                }
                specialSection.Lines.Add(new Line
                {
                    Label = special.LabelCap,
                    Value = special.ValueString,
                    Tooltip = special.stat?.description ?? "",
                    Priority = special.DisplayPriorityWithinCategory
                });
            }

            foreach (StatCategoryDef category in order)
            {
                Section section = map[category];
                if (section.Lines.Count == 0)
                {
                    continue;
                }
                section.Lines = section.Lines
                    .OrderByDescending(line => line.Priority)
                    .ThenBy(line => line.Label, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                sections.Add(section);
            }
            return sections;
        }

        private static List<StatCategoryDef> CategoryOrder(ThingDef def)
        {
            List<StatCategoryDef> order = new List<StatCategoryDef>
            {
                StatCategoryDefOf.BasicsImportant,
                StatCategoryDefOf.EquippedStatOffsets
            };
            if (def.IsWeapon || def.equipmentType == EquipmentType.Primary)
            {
                order.Add(StatCategoryDefOf.Weapon);
                order.Add(StatCategoryDefOf.Weapon_Melee);
                order.Add(StatCategoryDefOf.Weapon_Ranged);
            }
            if (def.IsApparel)
            {
                order.Add(StatCategoryDefOf.Apparel);
                order.Add(StatCategoryDefOf.StuffStatFactors);
                order.Add(StatCategoryDefOf.StuffStatOffsets);
            }
            if (def.IsDrug)
            {
                order.Add(StatCategoryDefOf.Drug);
                order.Add(StatCategoryDefOf.DrugAddiction);
            }
            order.Add(StatCategoryDefOf.Basics);
            return order;
        }

        private static void AddCustomLines(
            Dictionary<StatCategoryDef, Section> map,
            List<StatCategoryDef> order,
            ThingDef def,
            QualityCategory quality,
            ThingDef? stuff)
        {
            if (def.HasComp(typeof(CompQuality)))
            {
                Add(map, StatCategoryDefOf.BasicsImportant,
                    T("OrderedWork.Equipment.Metadata.Quality", "Quality"),
                    quality.GetLabel().CapitalizeFirst(), 99999);
            }
            if (def.MadeFromStuff)
            {
                Add(map, StatCategoryDefOf.BasicsImportant,
                    T("OrderedWork.Equipment.Metadata.Material", "Material"),
                    stuff?.LabelCap.ToString() ?? T("OrderedWork.Equipment.Metadata.NoMaterial", "none"), 99998);
            }
            if (def.IsApparel && def.apparel != null)
            {
                Add(map, StatCategoryDefOf.Apparel,
                    T("OrderedWork.Equipment.Metadata.Layers", "Layers"),
                    string.Join(", ", def.apparel.layers.Select(layer => layer.LabelCap.ToString())), 99999);
                Add(map, StatCategoryDefOf.Apparel,
                    T("OrderedWork.Equipment.Metadata.BodyParts", "Body parts"),
                    string.Join(", ", def.apparel.bodyPartGroups.Select(group => group.LabelCap.ToString())), 99998);
            }
        }

        private static float PreviewPenetration(ProjectileProperties projectile)
        {
            float value = projectile.GetArmorPenetration(null);
            if (value <= 0f)
            {
                value = projectile.GetDamageAmount(null) * 0.015f;
            }
            return Mathf.Max(0f, value);
        }

        private static void Add(Dictionary<StatCategoryDef, Section> map, StatCategoryDef category,
            string label, string value, int priority)
        {
            if (!map.TryGetValue(category, out Section? section) || section == null)
            {
                return;
            }
            section.Lines.Add(new Line { Label = label, Value = value, Priority = priority });
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}
