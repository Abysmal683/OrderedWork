using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    internal sealed class EquipmentMetadataState
    {
        public string? SelectedDefName;
        public string? HoverDefName;
        public string? CompareDefName;
        public bool Compare;
    }

    /// <summary>
    /// Reusable 40/60 metadata panel. Summary, detail and two-item comparison.
    /// </summary>
    internal static class EquipmentMetadataPanel
    {
        private static Vector2 summaryScroll;
        private static List<SummaryRow>? cachedSummary;
        private static EquipmentSet? cachedSummarySet;
        private static Pawn? cachedSummaryPawn;
        private static int cachedSummaryTick;

        public static void Draw(
            Rect rect,
            EquipmentSet? set,
            EquipmentCatalogSnapshot catalog,
            EquipmentMetadataState state,
            Pawn? pawn = null)
        {
            try
            {
                Widgets.DrawBoxSolid(rect, UiColors.EmptyColumn);
                Rect[] cols = UiFlex.Columns(UiInset.All(rect, 6f), 8f, 1f, 1f);
                DrawSummary(cols[0], set, catalog, pawn);
                DrawDetail(cols[1], state, catalog, pawn);
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Equipment metadata failed: " + exception, 817234);
                Widgets.Label(rect, OrderedWorkText.T("OrderedWork.Equipment.Metadata.Failed", "Metadata unavailable."));
            }
        }

        private static void DrawSummary(Rect area, EquipmentSet? set, EquipmentCatalogSnapshot catalog, Pawn? pawn)
        {
            UiRows rows = new UiRows(area, 24f, 6f);
            Widgets.Label(rows.Next(), OrderedWorkText.T("OrderedWork.Equipment.Metadata.Summary", "Summary"));
            Rect list = rows.Remaining;
            if (set == null)
            {
                Widgets.Label(list, OrderedWorkText.T("OrderedWork.Equipment.Metadata.NoSet", "No set."));
                return;
            }

            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (cachedSummary == null || !ReferenceEquals(cachedSummarySet, set)
                || !ReferenceEquals(cachedSummaryPawn, pawn) || tick - cachedSummaryTick > 15)
            {
                cachedSummary = BuildSummary(set, catalog, pawn);
                cachedSummarySet = set;
                cachedSummaryPawn = pawn;
                cachedSummaryTick = tick;
            }
            List<SummaryRow> summary = cachedSummary;
            float summaryRowHeight = UiCard.RowHeight(true);
            float summaryContentHeight = 4f;
            string contentSection = "";
            foreach (SummaryRow item in summary)
            {
                if (!string.Equals(contentSection, item.Section, StringComparison.Ordinal))
                {
                    contentSection = item.Section;
                    summaryContentHeight += 20f;
                }
                summaryContentHeight += summaryRowHeight + 4f;
            }
            UiScrollPane.Draw(list, ref summaryScroll, Mathf.Max(list.height, summaryContentHeight), typeof(EquipmentMetadataPanel), delegate(Rect view)
            {
                UiRows listRows = new UiRows(view, summaryRowHeight, 4f);
                string section = "";
                foreach (SummaryRow item in summary)
                {
                    if (!string.Equals(section, item.Section, StringComparison.Ordinal))
                    {
                        section = item.Section;
                        Widgets.Label(listRows.Next(20f), SectionLabel(section));
                    }
                    Rect row = listRows.Next();
                    string sub = item.SubLabel;
                    UiCard.Draw(row, item.Label, sub, false, null, item.Tooltip);
                    UiSourceIcons.Draw(new Rect(row.xMax - 78f, row.y, 72f, row.height), item.Sources);
                }
            });
        }

        private static void DrawDetail(Rect area, EquipmentMetadataState state, EquipmentCatalogSnapshot catalog, Pawn? pawn)
        {
            UiRows rows = new UiRows(area, 24f, 6f);
            Rect header = rows.Next(28f);
            Rect[] headerCols = UiFlex.Columns(header, 6f, 2f, 1f, 1f, 1f);
            Widgets.Label(headerCols[0], OrderedWorkText.T("OrderedWork.Equipment.Metadata.Detail", "Detail"));
            if (UiButtonBar.Button(headerCols[1], OrderedWorkText.T("OrderedWork.Equipment.Metadata.Compare", "Compare"), true, null, state.Compare ? UiColors.WarningText : null))
            {
                state.Compare = !state.Compare;
                if (state.Compare && string.IsNullOrWhiteSpace(state.CompareDefName))
                {
                    state.CompareDefName = state.SelectedDefName ?? state.HoverDefName;
                }
            }
            if (state.SelectedDefName != null && UiButtonBar.Button(headerCols[2], OrderedWorkText.T("OrderedWork.Equipment.Metadata.Unpin", "Unpin")))
            {
                state.SelectedDefName = null;
            }
            if (state.Compare && UiButtonBar.Button(headerCols[3], OrderedWorkText.T("OrderedWork.Equipment.Metadata.Pick", "Pick")))
            {
                List<FloatMenuOption> options = catalog.Footprints.Keys
                    .OrderBy(value => value, StringComparer.Ordinal)
                    .Take(200)
                    .Select(defName => new FloatMenuOption(defName, delegate { state.CompareDefName = defName; }))
                    .ToList();
                if (options.Count > 0)
                {
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            }

            string? displayed = state.SelectedDefName ?? state.HoverDefName;
            Rect body = rows.Remaining;
            if (state.Compare)
            {
                Rect[] panes = UiFlex.Columns(body, 8f, 1f, 1f);
                DrawItemPane(panes[0], displayed, pawn);
                DrawItemPane(panes[1], state.CompareDefName, pawn);
            }
            else
            {
                DrawItemPane(body, displayed, pawn);
            }
        }

        private static void DrawItemPane(Rect area, string? selectedDefName, Pawn? pawn)
        {
            if (string.IsNullOrWhiteSpace(selectedDefName))
            {
                Widgets.Label(area, OrderedWorkText.T("OrderedWork.Equipment.Metadata.Select", "Select an item."));
                return;
            }

            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(selectedDefName);
            if (def == null)
            {
                Widgets.Label(area, selectedDefName);
                return;
            }

            bool isWeapon = def.IsWeapon || def.equipmentType == EquipmentType.Primary;
            Thing? thing = isWeapon ? null : GetThing(def, pawn);
            UiRows rows = new UiRows(area, 24f, 6f);
            Rect header = rows.Next(28f);
            Rect[] headerCols = UiFlex.Columns(header, 6f, 3f, 1f);
            Widgets.Label(headerCols[0], def.LabelCap.ToString());
            if (UiButtonBar.Button(headerCols[1], OrderedWorkText.T("OrderedWork.Equipment.Metadata.InfoCard", "Info card")))
            {
                if (thing != null)
                {
                    Find.WindowStack.Add(new Dialog_InfoCard(thing));
                }
            }

            if (isWeapon)
            {
                if (!string.IsNullOrWhiteSpace(def.description))
                {
                    Widgets.Label(rows.Next(44f), def.description);
                }
                DrawWeaponStats(rows.Remaining, def);
                return;
            }
            if (thing == null)
            {
                Widgets.Label(rows.Remaining, def.LabelCap.ToString());
                return;
            }

            string material = def.MadeFromStuff
                ? (thing.Stuff?.LabelCap.ToString() ?? OrderedWorkText.T("OrderedWork.Equipment.Metadata.NoMaterial", "none"))
                : OrderedWorkText.T("OrderedWork.Equipment.Metadata.NoMaterial", "none");
            Widgets.Label(rows.Next(20f), OrderedWorkText.T("OrderedWork.Equipment.Metadata.Material", "Material") + ": " + material);
            if (QualityUtility.TryGetQuality(thing, out QualityCategory quality))
            {
                Widgets.Label(rows.Next(20f), OrderedWorkText.T("OrderedWork.Equipment.Metadata.Quality", "Quality") + ": "
                    + QualityUtility.GetLabel(quality));
            }

            Rect statsRect = rows.Remaining;
            StatsReportUtility.DrawStatsReport(statsRect, thing);
        }
        private static void DrawWeaponStats(Rect area, ThingDef def)
        {
            UiRows rows = new UiRows(area, 20f, 4f);
            VerbProperties? ranged = def.Verbs?.FirstOrDefault(verb => verb != null && verb.Ranged);
            if (ranged != null)
            {
                Widgets.Label(rows.Next(), OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponRanged", "Ranged"));
                Widgets.Label(rows.Next(), OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponRange", "Range ")
                    + ranged.range.ToString("0.#") + " · "
                    + OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponWarmup", "Warmup ")
                    + ranged.warmupTime.ToString("0.00") + "s · "
                    + OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponCooldown", "Cooldown ")
                    + ranged.defaultCooldownTime.ToString("0.00") + "s");
                Widgets.Label(rows.Next(), OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponBurst", "Burst ")
                    + ranged.burstShotCount + " / " + (ranged.ticksBetweenBurstShots / 60f).ToString("0.00") + "s");
                ProjectileProperties? projectile = ranged.defaultProjectile?.projectile;
                if (projectile != null)
                {
                    Thing? weapon = null;
                    Widgets.Label(rows.Next(), OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponDamage", "Damage ")
                        + projectile.GetDamageAmount(weapon!, null) + " · "
                        + OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponPenetration", "Penetration ")
                        + projectile.GetArmorPenetration(null).ToStringPercent() + " · "
                        + (projectile.damageDef?.LabelCap.ToString() ?? ""));
                }
                Widgets.Label(rows.Next(), OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponAccuracy", "Accuracy T ")
                    + ranged.accuracyTouch.ToStringPercent() + " · S " + ranged.accuracyShort.ToStringPercent()
                    + " · M " + ranged.accuracyMedium.ToStringPercent() + " · L " + ranged.accuracyLong.ToStringPercent());
            }

            if (def.tools != null)
            {
                foreach (Tool tool in def.tools)
                {
                    Widgets.Label(rows.Next(), OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponMelee", "Melee ")
                        + tool.LabelCap + " · "
                        + OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponDamage", "Damage ") + tool.power.ToString("0.#")
                        + " · " + OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponPenetration", "Penetration ")
                        + tool.armorPenetration.ToStringPercent() + " · "
                        + OrderedWorkText.T("OrderedWork.Equipment.Editor.WeaponCooldown", "Cooldown ")
                        + tool.cooldownTime.ToString("0.00") + "s");
                }
            }
        }
        private static List<SummaryRow> BuildSummary(EquipmentSet set, EquipmentCatalogSnapshot catalog, Pawn? pawn)
        {
            List<SummaryRow> result = new List<SummaryRow>();
            foreach (CellRule rule in set.Cells)
            {
                if (rule.Alternatives.Count == 0)
                {
                    continue;
                }
                string defName = rule.Alternatives.OrderBy(value => value.Priority).First().DefName;
                if (!catalog.Footprints.TryGetValue(defName, out ApparelFootprint? footprint))
                {
                    continue;
                }
                foreach (ApparelSlotKey cell in footprint.Cells)
                {
                    BodyPartGroupDef? group = DefDatabase<BodyPartGroupDef>.GetNamedSilentFail(cell.BodyPartGroupDefName);
                    ApparelLayerDef? layer = DefDatabase<ApparelLayerDef>.GetNamedSilentFail(cell.ApparelLayerDefName);
                    string armor = ArmorLine(defName, pawn);
                    result.Add(new SummaryRow
                    {
                        Section = "Body",
                        Label = (group == null ? cell.BodyPartGroupDefName : group.LabelCap.ToString())
                            + " · " + (layer == null ? cell.ApparelLayerDefName : layer.LabelCap.ToString()),
                        SubLabel = DefLabel(defName) + " · " + armor,
                        DefName = defName,
                        Tooltip = armor,
                        Sources = new List<string> { defName }
                    });
                }
            }

            HashSet<string> activeDefs = new HashSet<string>(
                result.Select(row => row.DefName), StringComparer.Ordinal);
            foreach (string defName in activeDefs)
            {
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                Thing? thing = def == null ? null : GetThing(def, pawn);
                if (thing == null)
                {
                    continue;
                }
                result.Add(new SummaryRow
                {
                    Section = "Global",
                    Label = OrderedWorkText.T("OrderedWork.Equipment.Metadata.Insulation", "Insulation"),
                    SubLabel = (def?.LabelCap.ToString() ?? defName) + " · "
                        + OrderedWorkText.T("OrderedWork.Equipment.Metadata.Cold", "Cold") + " "
                        + thing.GetStatValue(StatDefOf.Insulation_Cold).ToStringTemperature()
                        + " · " + OrderedWorkText.T("OrderedWork.Equipment.Metadata.Heat", "Heat") + " "
                        + thing.GetStatValue(StatDefOf.Insulation_Heat).ToStringTemperature(),
                    DefName = defName,
                    Tooltip = defName,
                    Sources = new List<string> { defName }
                });
            }

            string? primary = pawn?.equipment?.Primary?.def.defName ?? set.PrimaryEquipmentDefName;
            if (!string.IsNullOrWhiteSpace(primary))
            {
                result.Add(new SummaryRow
                {
                    Section = "Equipment",
                    Label = OrderedWorkText.T("OrderedWork.Equipment.Metadata.Primary", "Primary"),
                    SubLabel = DefLabel(primary),
                    DefName = primary,
                    Tooltip = primary,
                    Sources = new List<string> { primary }
                });
            }

            if (pawn?.inventory?.innerContainer != null)
            {
                foreach (IGrouping<string, Thing> group in pawn.inventory.innerContainer
                    .Where(value => value != null)
                    .GroupBy(value => value.def.defName, StringComparer.Ordinal))
                {
                    result.Add(new SummaryRow
                    {
                        Section = "Inventory",
                        Label = OrderedWorkText.T("OrderedWork.Equipment.Metadata.Inventory", "Inventory"),
                        SubLabel = DefLabel(group.Key) + " x" + group.Sum(value => value.stackCount),
                        DefName = group.Key,
                        Tooltip = group.Key,
                        Sources = new List<string> { group.Key }
                    });
                }
            }
            else
            {
                foreach (InventoryTarget target in set.Inventory)
                {
                    result.Add(new SummaryRow
                    {
                        Section = "Inventory",
                        Label = OrderedWorkText.T("OrderedWork.Equipment.Metadata.Inventory", "Inventory"),
                        SubLabel = DefLabel(target.DefName) + " x" + target.Expected,
                        DefName = target.DefName,
                        Tooltip = target.DefName,
                        Sources = new List<string> { target.DefName }
                    });
                }
            }

            return result;
        }
        private static Thing? GetThing(ThingDef def, Pawn? pawn)
        {
            Apparel? worn = pawn?.apparel?.WornApparel?.FirstOrDefault(value =>
                value != null && string.Equals(value.def.defName, def.defName, StringComparison.Ordinal));
            if (worn != null)
            {
                return worn;
            }
            ThingDef? stuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null;
            return ThingMaker.MakeThing(def, stuff);
        }

        private static string ArmorLine(string defName, Pawn? pawn)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            Thing? thing = def == null ? null : GetThing(def, pawn);
            if (thing == null)
            {
                return "-";
            }
            return "S " + thing.GetStatValue(StatDefOf.ArmorRating_Sharp).ToStringPercent()
                + " · B " + thing.GetStatValue(StatDefOf.ArmorRating_Blunt).ToStringPercent()
                + " · H " + thing.GetStatValue(StatDefOf.ArmorRating_Heat).ToStringPercent();
        }

        private static string SectionLabel(string section)
        {
            return section switch
            {
                "Body" => OrderedWorkText.T("OrderedWork.Equipment.Metadata.Section.Body", "Body"),
                "Global" => OrderedWorkText.T("OrderedWork.Equipment.Metadata.Section.Global", "Global"),
                "Equipment" => OrderedWorkText.T("OrderedWork.Equipment.Metadata.Section.Equipment", "Equipment"),
                "Inventory" => OrderedWorkText.T("OrderedWork.Equipment.Metadata.Section.Inventory", "Inventory"),
                _ => section
            };
        }

        private static string DefLabel(string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return def == null ? defName : def.LabelCap.ToString();
        }
        private sealed class SummaryRow
        {
            public string Section = "";
            public string Label = "";
            public string SubLabel = "";
            public string DefName = "";
            public string Tooltip = "";
            public List<string> Sources = new List<string>();
        }
    }
}
