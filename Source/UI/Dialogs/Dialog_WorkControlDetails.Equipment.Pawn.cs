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
    public partial class Dialog_WorkControlDetails
    {
        private sealed class AddableCandidate
        {
            public string DefName = "";
            public string Label = "";
            public string Details = "";
            public string Tooltip = "";
            public Apparel? Copy;
            public EquipmentCandidateColor Color;
        }

        private ApparelSlotKey? selectedPawnCell;
        private int selectedPawnLayerTab;
        private string equipmentAddSearch = "";
        private EquipmentViewLayout? equipmentPawnCellLayout;
        private EquipmentCatalogSnapshot? equipmentPawnCellLayoutCatalog;
        private Vector2 equipmentCellsScroll;
        private Vector2 equipmentAddScroll;
        private List<AddableCandidate>? equipmentAddCandidates;
        private ApparelSlotKey? equipmentAddCacheCell;
        private int equipmentAddCacheTick = -1;
        private Pawn? equipmentAddCachePawn;
        private EquipmentEffectivePlan? equipmentAddCachePlan;

        private void ResetPawnWorkspaceState()
        {
            selectedPawnCell = null;
            selectedPawnLayerTab = 0;
            equipmentAddSearch = "";
            equipmentPawnCellLayout = null;
            equipmentPawnCellLayoutCatalog = null;
            equipmentCellsScroll = Vector2.zero;
            equipmentAddScroll = Vector2.zero;
            equipmentAddCandidates = null;
            equipmentAddCacheCell = null;
            equipmentAddCacheTick = -1;
            equipmentAddCachePawn = null;
            equipmentAddCachePlan = null;
        }

        private void DrawPawnHeader(Rect area)
        {
            float capacity = pawn.GetStatValue(StatDefOf.CarryingCapacity);
            float gearMass = MassUtility.GearAndInventoryMass(pawn);
            string weight = gearMass.ToString("0.#") + " / " + capacity.ToString("0.#") + " kg";
            string carrying = pawn.carryTracker?.CarriedThing?.LabelCap.ToString() ?? "—";

            Rect portrait = new Rect(area.x, area.y, EquipmentUiMetrics.PawnPortraitWidth,
                EquipmentUiMetrics.PawnPortraitHeight);
            GUI.DrawTexture(portrait,
                PortraitsCache.Get(pawn, new Vector2(128f, 192f), Rot4.South),
                ScaleMode.ScaleToFit, true);

            float textX = portrait.xMax + EquipmentUiMetrics.PawnPortraitGap;
            float textWidth = Mathf.Max(0f, area.width - portrait.width - EquipmentUiMetrics.PawnPortraitGap);
            Widgets.Label(new Rect(textX, area.y, textWidth, 22f),
                OrderedWorkText.T("OrderedWork.Equipment.CurrentGear", "Current gear"));
            Widgets.Label(new Rect(textX, area.y + 22f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Weight", "Weight") + ": " + weight);
            Widgets.Label(new Rect(textX, area.y + 42f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Carrying", "Carrying") + ": " + carrying);
            string primary = pawn.equipment?.Primary?.LabelCap.ToString() ?? "—";
            Widgets.Label(new Rect(textX, area.y + 62f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Primary", "Primary") + ": " + primary);
            int inventoryCount = pawn.inventory?.innerContainer?.Count ?? 0;
            Widgets.Label(new Rect(textX, area.y + 82f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Inventory", "Inventory") + ": " + inventoryCount);
        }

        private void DrawPawnCells(Rect area, EquipmentEffectivePlan? plan, EquipmentCatalogSnapshot catalog)
        {
            Rect header = new Rect(area.x, area.y, area.width, 22f);
            Widgets.Label(header, OrderedWorkText.T("OrderedWork.Equipment.Cells", "Cells"));
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(header, selectedPawnCell.HasValue
                ? CellName(selectedPawnCell.Value)
                : OrderedWorkText.T("OrderedWork.Equipment.SelectCell", "Select a cell."));
            Text.Anchor = TextAnchor.UpperLeft;

            EquipmentViewLayout layout = GetPawnCellLayout(catalog);
            if (layout.Tabs.Count == 0)
            {
                Widgets.Label(new Rect(area.x, area.y + 28f, area.width, 24f),
                    OrderedWorkText.T("OrderedWork.Equipment.NoCells", "No apparel cells."));
                return;
            }

            selectedPawnLayerTab = Mathf.Clamp(selectedPawnLayerTab, 0, layout.Tabs.Count - 1);
            Rect tabsRow = new Rect(area.x, area.y + 26f, area.width, 22f);
            float[] weights = Enumerable.Repeat(1f, layout.Tabs.Count).ToArray();
            Rect[] tabs = UiFlex.Columns(tabsRow, 4f, weights);
            for (int i = 0; i < layout.Tabs.Count; i++)
            {
                EquipmentViewTab tab = layout.Tabs[i];
                if (UiButtonBar.Button(tabs[i], LayerLabel(tab.Id), true, tab.Id,
                    i == selectedPawnLayerTab ? UiColors.CompareBlue : null))
                {
                    selectedPawnLayerTab = i;
                    selectedPawnCell = null;
                }
            }

            EquipmentViewTab selectedTab = layout.Tabs[selectedPawnLayerTab];
            Dictionary<ApparelSlotKey, Apparel> worn = BuildWornCellMap(catalog);
            int maxCells = selectedTab.Rows.Count == 0 ? 1 : selectedTab.Rows.Max(row => row.Cells.Count);
            Rect body = new Rect(area.x, area.y + 54f, area.width,
                Mathf.Max(0f, area.height - 54f));
            float cellSize = Mathf.Clamp((body.width - 116f) / Mathf.Max(1, maxCells) - 6f, 26f, 42f);
            float contentHeight = Mathf.Max(body.height, selectedTab.Rows.Count * (cellSize + 10f) + 6f);
            float contentWidth = 110f + maxCells * (cellSize + 6f);
            UiScrollPane.Draw(body, ref equipmentCellsScroll, contentHeight, this,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(new Rect(0f, 4f, view.width, view.height - 4f),
                        cellSize, 10f);
                    int rowIndex = 0;
                    foreach (EquipmentViewRow row in selectedTab.Rows)
                    {
                        Rect rowRect = rows.Next();
                        if ((rowIndex++ & 1) == 1)
                        {
                            Widgets.DrawBoxSolid(rowRect, UiColors.RowZebra);
                        }
                        Rect labelRect = new Rect(rowRect.x + 6f, rowRect.y + 14f, 96f, 24f);
                        Widgets.LabelEllipses(labelRect, RowLabel(row.Id));
                        Rect cellsArea = new Rect(rowRect.x + 106f, rowRect.y,
                            Mathf.Max(0f, rowRect.width - 110f), cellSize);
                        for (int i = 0; i < row.Cells.Count; i++)
                        {
                            DrawPawnCell(UiGrid.Cell(cellsArea, i, cellSize, 6f), row.Cells[i], plan,
                                worn);
                        }
                    }
                }, true, contentWidth);

            if (!selectedPawnCell.HasValue && plan != null)
            {
                foreach (EquipmentViewRow row in selectedTab.Rows)
                {
                    foreach (ApparelSlotKey cell in row.Cells)
                    {
                        if (plan.ByCell.ContainsKey(cell))
                        {
                            selectedPawnCell = cell;
                            return;
                        }
                    }
                }
            }
        }

        private EquipmentViewLayout GetPawnCellLayout(EquipmentCatalogSnapshot catalog)
        {
            if (equipmentPawnCellLayout == null || equipmentPawnCellLayoutCatalog != catalog)
            {
                equipmentPawnCellLayout = EquipmentViewLayout.Build(
                    catalog.Cells,
                    cell => cell.ApparelLayerDefName,
                    cell => cell.BodyPartGroupDefName);
                equipmentPawnCellLayoutCatalog = catalog;
                selectedPawnLayerTab = 0;
            }
            return equipmentPawnCellLayout;
        }

        private void DrawPawnCell(Rect rect, ApparelSlotKey cell, EquipmentEffectivePlan? plan,
            IReadOnlyDictionary<ApparelSlotKey, Apparel> worn)
        {
            bool selected = selectedPawnCell.HasValue && selectedPawnCell.Value == cell;
            EquipmentSelection? chosen = null;
            plan?.ByCell.TryGetValue(cell, out chosen);
            EquipmentCellState? state = null;
            plan?.Cells.TryGetValue(cell, out state);
            worn.TryGetValue(cell, out Apparel? wornPiece);
            Color fill = state?.Kind switch
            {
                EquipmentCellStateKind.Direct => UiColors.PreviewFill,
                EquipmentCellStateKind.Alternative => UiColors.CompareBlueFill,
                EquipmentCellStateKind.Interference => UiColors.PreviewWarningFill,
                EquipmentCellStateKind.Hole => UiColors.Card,
                _ => wornPiece != null || chosen != null ? UiColors.PreviewFill : UiColors.Card
            };
            bool hovered = Mouse.IsOver(rect);
            Widgets.DrawBoxSolid(rect, selected ? UiColors.PinnedGreen : fill);
            Widgets.DrawBox(rect, selected ? 2 : 1);
            if (hovered && !selected)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.AvailableHighlight;
                Widgets.DrawBox(UiInset.All(rect, 2f), 2);
                GUI.color = previous;
            }

            string? shownDef = wornPiece?.def.defName ?? chosen?.DefName;
            if (shownDef != null)
            {
                Texture2D? icon = ApparelIconResolver.IconOf(shownDef);
                if (icon != null)
                {
                    float iconSize = Mathf.Max(12f, Mathf.Min(rect.width, rect.height) - 14f);
                    GUI.DrawTexture(new Rect(rect.x + (rect.width - iconSize) * 0.5f,
                        rect.y + (rect.height - iconSize) * 0.5f, iconSize, iconSize), icon,
                        ScaleMode.ScaleToFit, true);
                }
            }

            string tooltip = CellName(cell);
            if (wornPiece != null)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Worn", "Worn") + ": "
                    + wornPiece.LabelCap + " (" + ApparelDetails(wornPiece) + ")";
            }
            if (chosen != null && (wornPiece == null
                || !string.Equals(wornPiece.def.defName, chosen.DefName, StringComparison.Ordinal)))
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Planned", "Planned") + ": "
                    + DefLabel(chosen.DefName);
            }
            if (state != null)
            {
                if (state.Kind == EquipmentCellStateKind.Hole)
                {
                    tooltip += "\n" + T("OrderedWork.Equipment.Editor.Hole", "Hole");
                }
                else if (state.Kind == EquipmentCellStateKind.Interference
                    && !string.IsNullOrWhiteSpace(state.DefName))
                {
                    tooltip += "\n" + T("OrderedWork.Equipment.Editor.ReservedBy", "Reserved by")
                        + " " + DefLabel(state.DefName);
                }
                if (!string.IsNullOrWhiteSpace(state.Blocker))
                {
                    tooltip += "\n" + T("OrderedWork.Equipment.Editor.BlockedBy", "Blocked by")
                        + " " + DefLabel(state.Blocker);
                }
            }
            TooltipHandler.TipRegion(rect, tooltip);
            if (Widgets.ButtonInvisible(rect))
            {
                selectedPawnCell = cell;
            }
        }

        private Dictionary<ApparelSlotKey, Apparel> BuildWornCellMap(EquipmentCatalogSnapshot catalog)
        {
            Dictionary<ApparelSlotKey, Apparel> result = new Dictionary<ApparelSlotKey, Apparel>();
            foreach (Apparel apparel in pawn.apparel?.WornApparel ?? new List<Apparel>())
            {
                if (apparel == null
                    || !catalog.Footprints.TryGetValue(apparel.def.defName, out ApparelFootprint? footprint)
                    || footprint == null)
                {
                    continue;
                }
                foreach (ApparelSlotKey cell in footprint.Cells)
                {
                    if (!result.ContainsKey(cell))
                    {
                        result[cell] = apparel;
                    }
                }
            }
            return result;
        }

        private void DrawAddable(Rect area, EquipmentEffectivePlan? plan, EquipmentCatalogSnapshot catalog)
        {
            Rect header = new Rect(area.x, area.y, area.width, 22f);
            Widgets.Label(header, OrderedWorkText.T("OrderedWork.Equipment.Addable", "Addable"));
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(header, selectedPawnCell.HasValue
                ? CellName(selectedPawnCell.Value)
                : OrderedWorkText.T("OrderedWork.Equipment.SelectCell", "Select a cell."));
            Text.Anchor = TextAnchor.UpperLeft;

            Rect searchRect = new Rect(area.x, area.y + 26f, area.width, 24f);
            equipmentAddSearch = UiSearchField.Draw(searchRect, equipmentAddSearch,
                OrderedWorkText.T("OrderedWork.Equipment.AddSearchTip",
                    "Search apparel available on the map for the selected cell."));

            Rect list = new Rect(area.x, area.y + 54f, area.width, Mathf.Max(0f, area.height - 54f));
            if (!selectedPawnCell.HasValue)
            {
                Widgets.Label(list, OrderedWorkText.T("OrderedWork.Equipment.SelectCell", "Select a cell."));
                return;
            }

            List<AddableCandidate> candidates = GetAddableCandidates(plan, catalog, selectedPawnCell.Value);
            if (!string.IsNullOrWhiteSpace(equipmentAddSearch))
            {
                string search = equipmentAddSearch.Trim();
                candidates = candidates
                    .Where(candidate => candidate.Label.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                        || candidate.DefName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
            }
            if (candidates.Count == 0)
            {
                Widgets.Label(list, OrderedWorkText.T("OrderedWork.Equipment.NoAddable",
                    "No available copies for this cell."));
                return;
            }

            float rowHeight = UiCard.RowHeight(true);
            UiScrollPane.Draw(list, ref equipmentAddScroll,
                Mathf.Max(list.height, candidates.Count * (rowHeight + 4f) + 4f), this,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, rowHeight, 4f);
                    foreach (AddableCandidate candidate in candidates)
                    {
                        Rect row = rows.Next();
                        bool blocked = candidate.Color == EquipmentCandidateColor.Yellow;
                        string tooltip = candidate.Tooltip + "\n"
                            + (blocked
                                ? T("OrderedWork.Equipment.EquipDirectBlocked",
                                    "This copy does not fit the selected cell.")
                                : T("OrderedWork.Equipment.EquipDirect",
                                    "Click to equip this exact copy."));
                        Color? tint = blocked
                            ? UiColors.WarningText
                            : candidate.Color == EquipmentCandidateColor.Blue
                                ? UiColors.CompareBlue
                                : null;
                        if (UiCard.Draw(row, candidate.Label, candidate.Details, false,
                            ApparelIconResolver.IconOf(candidate.DefName), tooltip, null, null,
                            !blocked, tint))
                        {
                            EquipCandidate(candidate);
                        }
                    }
                });
        }

        private List<AddableCandidate> GetAddableCandidates(EquipmentEffectivePlan? plan,
            EquipmentCatalogSnapshot catalog, ApparelSlotKey cell)
        {
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (equipmentAddCandidates != null && equipmentAddCachePawn == pawn
                && equipmentAddCacheCell.HasValue && equipmentAddCacheCell.Value == cell
                && ReferenceEquals(equipmentAddCachePlan, plan)
                && tick - equipmentAddCacheTick < 60)
            {
                return equipmentAddCandidates;
            }

            List<AddableCandidate> result = new List<AddableCandidate>();
            foreach (KeyValuePair<string, ApparelFootprint> pair in catalog.Footprints)
            {
                ApparelFootprint footprint = pair.Value;
                if (footprint == null || !footprint.Cells.Contains(cell))
                {
                    continue;
                }

                Apparel? copy = EquipmentStockService.FindAvailableApparel(pawn, pair.Key, null, false);
                if (copy == null)
                {
                    continue;
                }

                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(pair.Key);
                if (def == null)
                {
                    continue;
                }
                EquipmentCandidateEvaluation evaluation = plan?.EvaluateCandidate(pair.Key)
                    ?? new EquipmentCandidateEvaluation { Color = EquipmentCandidateColor.Gray };
                string details = ApparelDetails(copy);
                result.Add(new AddableCandidate
                {
                    DefName = pair.Key,
                    Label = def.LabelCap.ToString(),
                    Details = details,
                    Tooltip = def.LabelCap + "\n" + details,
                    Copy = copy,
                    Color = evaluation.Color
                });
            }

            equipmentAddCandidates = result
                .OrderBy(candidate => CandidateRank(candidate.Color))
                .ThenBy(candidate => candidate.Label, StringComparer.OrdinalIgnoreCase)
                .Take(200)
                .ToList();
            equipmentAddCacheCell = cell;
            equipmentAddCachePawn = pawn;
            equipmentAddCachePlan = plan;
            equipmentAddCacheTick = tick;
            return equipmentAddCandidates;
        }

        private static int CandidateRank(EquipmentCandidateColor color)
        {
            return color switch
            {
                EquipmentCandidateColor.Green => 0,
                EquipmentCandidateColor.Blue => 1,
                EquipmentCandidateColor.Yellow => 2,
                _ => 3
            };
        }

        private void EquipCandidate(AddableCandidate candidate)
        {
            if (candidate.Copy == null || candidate.Copy.Destroyed || candidate.Copy.Wearer != null)
            {
                equipmentAddCandidates = null;
                Messages.Message(
                    OrderedWorkText.T("OrderedWork.Equipment.CopyUnavailable",
                        "That copy is no longer available."),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!EquipmentExecutionService.EquipApparelNow(pawn, candidate.Copy))
            {
                Messages.Message(
                    OrderedWorkText.T("OrderedWork.Equipment.EquipDirectFailed",
                        "Could not queue the Wear job."),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            equipmentAddCandidates = null;
            Messages.Message(
                string.Format(OrderedWorkText.T("OrderedWork.Equipment.EquipDirectQueued",
                    "Queued Wear for {0}."), candidate.Label),
                MessageTypeDefOf.TaskCompletion, false);
        }

        private static string ApparelDetails(Apparel apparel)
        {
            List<string> parts = new List<string>();
            if (apparel.TryGetQuality(out QualityCategory quality))
            {
                parts.Add(QualityUtility.GetLabel(quality).CapitalizeFirst());
            }
            if (apparel.Stuff != null)
            {
                parts.Add(apparel.Stuff.LabelCap.ToString());
            }
            parts.Add(apparel.HitPoints + "/" + apparel.MaxHitPoints);
            return string.Join(" · ", parts);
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
