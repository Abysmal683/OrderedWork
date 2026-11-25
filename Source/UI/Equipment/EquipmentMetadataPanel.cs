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
        public EquipmentItemPreview PreviewA = new EquipmentItemPreview();
        public EquipmentItemPreview PreviewB = new EquipmentItemPreview();
    }

    internal sealed class EquipmentItemPreview
    {
        public string? DefName;
        public QualityCategory Quality = QualityCategory.Normal;
        public string? StuffDefName;
        public Vector2 Scroll;

        public void Ensure(ThingDef def, Pawn? pawn)
        {
            if (def == null || string.Equals(DefName, def.defName, StringComparison.Ordinal))
            {
                return;
            }

            DefName = def.defName;
            Quality = QualityCategory.Normal;
            StuffDefName = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def)?.defName : null;
            Apparel? worn = pawn?.apparel?.WornApparel?.FirstOrDefault(value =>
                value != null && value.def == def);
            if (worn != null)
            {
                if (worn.TryGetQuality(out QualityCategory quality))
                {
                    Quality = quality;
                }
                if (worn.Stuff != null)
                {
                    StuffDefName = worn.Stuff.defName;
                }
            }
            Scroll = Vector2.zero;
        }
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
                Rect[] cols = UiFlex.Columns(rect, 8f, 0.3f, 0.7f);
                UiPanel.Draw(cols[0], UiColors.EmptyColumn, body => DrawSummary(body, set, catalog, pawn));
                UiPanel.Draw(cols[1], UiColors.EmptyColumn, body => DrawDetail(body, state, catalog, pawn));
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
                summaryContentHeight += SummaryRowHeight(item) + 4f;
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
                    Rect row = listRows.Next(SummaryRowHeight(item));
                    string sub = item.SubLabel;
                    UiCard.Draw(row, item.Label, sub, false, null, item.Tooltip, null, null, true, item.TextColor);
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
            bool canCompare = !string.IsNullOrWhiteSpace(state.SelectedDefName);
            if (UiButtonBar.Button(headerCols[1],
                OrderedWorkText.T("OrderedWork.Equipment.Metadata.Compare", "Compare"), canCompare,
                canCompare ? null : OrderedWorkText.T("OrderedWork.Equipment.Metadata.PinFirst", "Pin an item first."),
                state.Compare ? UiColors.WarningText : null))
            {
                state.Compare = !state.Compare;
                state.CompareDefName = state.Compare ? state.SelectedDefName : null;
            }
            if (!canCompare && state.Compare)
            {
                state.Compare = false;
                state.CompareDefName = null;
            }
            bool hasPin = state.SelectedDefName != null;
            if (UiButtonBar.Button(headerCols[2],
                OrderedWorkText.T("OrderedWork.Equipment.Metadata.Unpin", "Unpin"), hasPin,
                hasPin ? null : OrderedWorkText.T("OrderedWork.Equipment.Metadata.NoPin", "No pinned item.")))
            {
                state.SelectedDefName = null;
                state.Compare = false;
                state.CompareDefName = null;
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
                PaneData? left = BuildPane(state.CompareDefName, pawn, state.PreviewB);
                PaneData? right = BuildPane(displayed, pawn, state.PreviewA);
                Dictionary<string, string> leftValues = Flatten(left);
                Dictionary<string, string> rightValues = Flatten(right);
                DrawPane(panes[0], left, UiColors.CompareBlue,
                    label => ValueColor(label, leftValues, rightValues));
                DrawPane(panes[1], right, UiColors.SelectionGreen,
                    label => ValueColor(label, rightValues, leftValues));
            }
            else
            {
                DrawPane(body, BuildPane(displayed, pawn, state.PreviewA), null, null);
            }
        }

        private sealed class PaneData
        {
            public ThingDef Def = null!;
            public EquipmentItemPreview Preview = null!;
            public List<EquipmentItemDetails.Section> Sections = new List<EquipmentItemDetails.Section>();
        }

        private static PaneData? BuildPane(string? defName, Pawn? pawn, EquipmentItemPreview preview)
        {
            if (string.IsNullOrWhiteSpace(defName))
            {
                return null;
            }
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                return null;
            }
            preview.Ensure(def, pawn);
            ThingDef? stuff = preview.StuffDefName != null
                ? DefDatabase<ThingDef>.GetNamedSilentFail(preview.StuffDefName)
                : null;
            return new PaneData
            {
                Def = def,
                Preview = preview,
                Sections = EquipmentItemDetails.Build(def, stuff, preview.Quality)
            };
        }

        private static Dictionary<string, string> Flatten(PaneData? pane)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            if (pane == null)
            {
                return values;
            }
            foreach (EquipmentItemDetails.Section section in pane.Sections)
            {
                foreach (EquipmentItemDetails.Line line in section.Lines)
                {
                    values[line.Label] = line.Value;
                }
            }
            return values;
        }

        private static Color? ValueColor(string label, Dictionary<string, string> own,
            Dictionary<string, string> other)
        {
            if (!own.TryGetValue(label, out string? value))
            {
                return null;
            }
            if (!other.TryGetValue(label, out string? otherValue))
            {
                return UiColors.ConfirmDanger;
            }
            return string.Equals(value, otherValue, StringComparison.Ordinal)
                ? UiColors.WarningText
                : UiColors.SelectionGreen;
        }

        private static void DrawPane(Rect area, PaneData? pane, Color? accent, Func<string, Color?>? valueColor)
        {
            if (pane == null)
            {
                Widgets.Label(area, OrderedWorkText.T("OrderedWork.Equipment.Metadata.Select", "Select an item."));
                return;
            }

            Text.Font = GameFont.Small;
            UiRows rows = new UiRows(area, 24f, 6f);
            Rect header = rows.Next(28f);
            Rect[] headerCols = UiFlex.Columns(header, 6f, 3f, 1f, 1f, 1f);
            Color previous = GUI.color;
            if (accent.HasValue)
            {
                GUI.color = accent.Value;
            }
            Widgets.Label(headerCols[0], pane.Def.LabelCap.ToString());
            GUI.color = previous;
            if (pane.Def.HasComp(typeof(CompQuality))
                && UiButtonBar.Button(headerCols[1],
                    OrderedWorkText.T("OrderedWork.Equipment.Metadata.Quality", "Quality"), true,
                    OrderedWorkText.T("OrderedWork.Equipment.Metadata.ChooseQuality", "Choose the preview quality.")))
            {
                OpenQualityMenu(pane.Preview);
            }
            if (pane.Def.MadeFromStuff
                && UiButtonBar.Button(headerCols[2],
                    OrderedWorkText.T("OrderedWork.Equipment.Metadata.Material", "Material"), true,
                    OrderedWorkText.T("OrderedWork.Equipment.Metadata.ChooseMaterial", "Choose the preview material.")))
            {
                OpenStuffMenu(pane.Def, pane.Preview);
            }
            if (UiButtonBar.Button(headerCols[3],
                OrderedWorkText.T("OrderedWork.Equipment.Metadata.InfoCard", "Info card")))
            {
                OpenInfoCard(pane.Def, pane.Preview);
            }

            List<EquipmentItemDetails.Section> sections = pane.Sections;
            Rect body = rows.Remaining;
            float contentHeight = 6f;
            float contentWidth = Mathf.Max(body.width, 120f);
            foreach (EquipmentItemDetails.Section section in sections)
            {
                contentHeight += 22f + section.Lines.Count * 24f + 10f;
                contentWidth = Mathf.Max(contentWidth, Text.CalcSize(section.Title).x + 12f);
                foreach (EquipmentItemDetails.Line line in section.Lines)
                {
                    contentWidth = Mathf.Max(contentWidth, Text.CalcSize(line.Label + ": " + line.Value).x + 16f);
                }
            }

            UiScrollPane.Draw(body, ref pane.Preview.Scroll, Mathf.Max(body.height, contentHeight),
                pane.Preview, delegate(Rect view)
                {
                    Text.Font = GameFont.Small;
                    UiRows listRows = new UiRows(view, 22f, 2f);
                    foreach (EquipmentItemDetails.Section section in sections)
                    {
                        Widgets.Label(listRows.Next(20f), section.Title);
                        bool zebra = false;
                        foreach (EquipmentItemDetails.Line line in section.Lines)
                        {
                            Rect row = listRows.Next();
                            if (zebra)
                            {
                                Widgets.DrawBoxSolid(row, UiColors.RowZebra);
                            }
                            zebra = !zebra;
                            DrawLine(row, line, valueColor);
                            if (!string.IsNullOrWhiteSpace(line.Tooltip))
                            {
                                TooltipHandler.TipRegion(row, line.Tooltip);
                            }
                        }
                        listRows.Next(8f);
                    }
                }, true, contentWidth, false);
        }

        private static void DrawLine(Rect row, EquipmentItemDetails.Line line, Func<string, Color?>? valueColor)
        {
            string label = line.Label + ": ";
            float labelWidth = Mathf.Min(Text.CalcSize(label).x, row.width);
            Widgets.Label(new Rect(row.x, row.y, labelWidth, row.height), label);
            Color? color = valueColor?.Invoke(line.Label);
            Color previous = GUI.color;
            if (color.HasValue)
            {
                GUI.color = color.Value;
            }
            Widgets.Label(new Rect(row.x + labelWidth, row.y, Mathf.Max(0f, row.width - labelWidth), row.height), line.Value);
            GUI.color = previous;
        }

        private static void OpenQualityMenu(EquipmentItemPreview preview)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (QualityCategory quality in Enum.GetValues(typeof(QualityCategory)))
            {
                QualityCategory captured = quality;
                options.Add(new FloatMenuOption(QualityUtility.GetLabel(captured).CapitalizeFirst(),
                    delegate { preview.Quality = captured; }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void OpenStuffMenu(ThingDef def, EquipmentItemPreview preview)
        {
            List<ThingDef> stuffs = GenStuff.AllowedStuffsFor(def)
                .Where(stuff => stuff != null)
                .OrderBy(stuff => stuff.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                .ThenBy(stuff => stuff.defName, StringComparer.Ordinal)
                .ToList();
            Find.WindowStack.Add(new Dialog_SearchableStuff(stuffs, selected =>
            {
                preview.StuffDefName = selected;
            }));
        }

        private static void OpenInfoCard(ThingDef def, EquipmentItemPreview preview)
        {
            ThingDef? stuff = def.MadeFromStuff && preview.StuffDefName != null
                ? DefDatabase<ThingDef>.GetNamedSilentFail(preview.StuffDefName)
                : null;
            if (def.IsWeapon || def.equipmentType == EquipmentType.Primary)
            {
                Find.WindowStack.Add(new Dialog_InfoCard(def, stuff, null));
                return;
            }

            Thing? thing = CreatePreviewThing(def, preview);
            if (thing != null)
            {
                Find.WindowStack.Add(new Dialog_InfoCard(thing));
            }
        }

        private static Thing? CreatePreviewThing(ThingDef def, EquipmentItemPreview preview)
        {
            if (def == null)
            {
                return null;
            }
            ThingDef? stuff = def.MadeFromStuff
                ? (preview.StuffDefName != null
                    ? DefDatabase<ThingDef>.GetNamedSilentFail(preview.StuffDefName)
                    : GenStuff.DefaultStuffFor(def))
                : null;
            Thing thing = ThingMaker.MakeThing(def, stuff);
            CompQuality? quality = thing.TryGetComp<CompQuality>();
            if (quality != null)
            {
                quality.SetQuality(preview.Quality, null);
            }
            return thing;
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

            string? primary = pawn?.equipment?.Primary?.def.defName ?? set.PrimaryEquipmentAlternatives?.FirstOrDefault();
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

            float expectedWeight = EquipmentWeightCalculator.ExpectedWeight(set, MassOf);
            float capacity = pawn != null ? pawn.GetStatValue(StatDefOf.CarryingCapacity) : ReferenceCapacity();
            bool over = capacity > 0f && expectedWeight > capacity;
            string weightText = "≈ " + expectedWeight.ToString("0.#") + " kg";
            if (capacity > 0f)
            {
                weightText += " / " + capacity.ToString("0.#") + " kg";
            }
            result.Add(new SummaryRow
            {
                Section = "Equipment",
                Label = OrderedWorkText.T("OrderedWork.Equipment.Metadata.Weight", "Expected weight") + "  " + weightText,
                SubLabel = "",
                Tooltip = pawn != null
                    ? OrderedWorkText.T("OrderedWork.Equipment.Metadata.WeightTip",
                        "Approximate gear weight (apparel, weapon and inventory). It never blocks equipment; yellow means it exceeds the pawn's carrying capacity.")
                    : OrderedWorkText.T("OrderedWork.Equipment.Metadata.WeightTipReference",
                        "Approximate gear weight (apparel, weapon and inventory). It never blocks equipment; yellow means it exceeds a baseline colono's carrying capacity."),
                TextColor = over ? UiColors.WarningText : (Color?)null,
                SingleLine = true
            });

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

        private static float MassOf(string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return def == null ? 0f : def.GetStatValueAbstract(StatDefOf.Mass);
        }

        private static float ReferenceCapacity()
        {
            return ThingDefOf.Human != null
                ? ThingDefOf.Human.GetStatValueAbstract(StatDefOf.CarryingCapacity)
                : StatDefOf.CarryingCapacity.defaultBaseValue;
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

        private static float SummaryRowHeight(SummaryRow item)
        {
            return UiCard.RowHeight(!item.SingleLine);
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
            public Color? TextColor;
            public bool SingleLine;
        }
    }
}
