using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Jobs;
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
    {        private void DrawPawnCells(Rect area, EquipmentCatalogSnapshot catalog)
        {
            Rect header = new Rect(area.x, area.y, area.width, 22f);
            string cellsTip = T("OrderedWork.Equipment.CellsLegendWorn",
                "Green: covered by worn equipment. Yellow: reserved/blocked by a worn footprint. Gray: empty. L: vanilla forced. Click selects; Shift/Ctrl toggles; right-click acts on the worn item.");
            string wornTip = T("OrderedWork.Equipment.WornLegend",
                "Simple list of equipped apparel. Click a row to filter Addable by the cells it occupies; right-click for actions.");
            string modeTip = (showWornView ? wornTip : cellsTip)
                + "\n" + SelectedCellsLabel();
            const float gap = 4f;
            float usable = Mathf.Max(0f, area.width - gap * 2f);
            float modeWidth = Mathf.Min(area.width,
                Mathf.Max(56f, usable * 0.2f));
            float moreWidth = usable >= 56f + 24f + 44f
                ? Mathf.Max(24f, usable * 0.2f)
                : 0f;
            if (modeWidth > usable - moreWidth - 44f)
            {
                modeWidth = Mathf.Min(usable, 56f);
            }
            Rect modeHeader = new Rect(header.x, header.y, modeWidth, header.height);
            if (UiButtonBar.ButtonEllipsis(modeHeader,
                showWornView
                    ? T("OrderedWork.Equipment.Worn", "Worn")
                    : T("OrderedWork.Equipment.Cells", "Cells"), true, modeTip))
            {
                showWornView = !showWornView;
            }

            if (showWornView)
            {
                DrawWornView(new Rect(area.x, area.y + 28f, area.width,
                    Mathf.Max(0f, area.height - 28f)), catalog);
                return;
            }

            EquipmentViewLayout layout = GetPawnCellLayout(catalog);
            if (layout.Tabs.Count == 0)
            {
                Widgets.Label(new Rect(area.x, area.y + 28f, area.width, 24f),
                    T("OrderedWork.Equipment.NoCells", "No apparel cells."));
                return;
            }

            selectedPawnLayerTab = Mathf.Clamp(selectedPawnLayerTab, 0, layout.Tabs.Count - 1);
            EquipmentViewTab selectedTab = layout.Tabs[selectedPawnLayerTab];
            float comboX = modeHeader.xMax + gap;
            float comboWidth = Mathf.Max(0f, area.xMax - comboX
                - (moreWidth > 0f ? moreWidth + gap : 0f));
            Rect combo = new Rect(comboX, area.y, comboWidth, 22f);
            if (comboWidth >= 44f && UiButtonBar.ButtonEllipsis(combo, TabLabel(selectedTab.Id), true,
                T("OrderedWork.Equipment.ChooseLayer", "Choose the layer group.")))
            {
                List<FloatMenuOption> options = new List<FloatMenuOption>();
                for (int i = 0; i < layout.Tabs.Count; i++)
                {
                    int index = i;
                    options.Add(new FloatMenuOption(TabLabel(layout.Tabs[i].Id), delegate
                    {
                        selectedPawnLayerTab = index;
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
            Rect cellActions = moreWidth > 0f
                ? new Rect(area.xMax - moreWidth, area.y, moreWidth, 22f)
                : new Rect(0f, 0f, 0f, 0f);
            if (moreWidth > 0f && UiButtonBar.ButtonEllipsis(cellActions,
                T("OrderedWork.Equipment.More", "More"),
                pawn.apparel != null,
                T("OrderedWork.Equipment.EquipmentActions", "Equipped item actions.")))
            {
                List<Apparel> worn = pawn.apparel?.WornApparel ?? new List<Apparel>();
                bool hasWorn = worn.Count > 0;
                bool allLocked = hasWorn && worn.All(IsVanillaForced);
                PawnWorkOrder? order = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
                Action? lockAll = hasWorn
                    ? (Action)delegate
                    {
                        foreach (Apparel apparel in worn)
                        {
                            pawn.outfits?.forcedHandler?.SetForced(apparel, !allLocked);
                        }
                        InventoriesChanged();
                    }
                    : null;
                Action? dropAll = hasWorn
                    ? (Action)delegate { ApplyToAllWorn(false, UiKeyBindings.QueueOrder); }
                    : null;
                Action? storeAll = hasWorn
                    ? (Action)delegate { ApplyToAllWorn(true, UiKeyBindings.QueueOrder); }
                    : null;
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                {
                    new FloatMenuOption(
                        T("OrderedWork.Equipment.WearPlannedApparel", "Wear planned apparel"),
                        order != null
                            ? delegate
                            {
                                EquipmentExecutionService.EquipApparelOnlyNow(
                                    pawn, order, catalog, GetEquipmentSets(),
                                    queue: UiKeyBindings.QueueOrder);
                            }
                            : null),
                    new FloatMenuOption(
                        allLocked
                            ? T("OrderedWork.Equipment.UnlockAllWorn", "Unlock all equipped")
                            : T("OrderedWork.Equipment.LockAllWorn", "Lock all equipped"),
                        lockAll),
                    new FloatMenuOption(
                        T("OrderedWork.Equipment.DropAllWorn", "Drop all equipped"),
                        dropAll),
                    new FloatMenuOption(
                        T("OrderedWork.Equipment.StoreAllWorn", "Remove and store all"),
                        storeAll)
                }));
            }

            BuildWornCoverage(catalog, out Dictionary<ApparelSlotKey, List<Apparel>> direct,
                out HashSet<ApparelSlotKey> blocked);
            Dictionary<ApparelSlotKey, Apparel> forcedPieces = BuildVanillaForcedCellMap(catalog);
            Dictionary<ApparelSlotKey, List<Apparel>> pending = BuildPendingCoverage(catalog);
            int maxCells = selectedTab.Rows.Count == 0 ? 1 : selectedTab.Rows.Max(row => row.Cells.Count);
            Rect body = new Rect(area.x, area.y + 28f, area.width,
                Mathf.Max(0f, area.height - 28f));
            float cellSize = Mathf.Clamp((body.width - 116f) / Mathf.Max(1, maxCells) - 6f, 24f, 34f);
            float contentHeight = Mathf.Max(body.height,
                selectedTab.Rows.Count * (cellSize + 10f) + 6f);
            float contentWidth = 110f + maxCells * (cellSize + 6f);
            UiScrollPane.Draw(body, ref equipmentCellsScroll, contentHeight, cellsScrollOwner,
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
                        DrawRowLabel(rowRect, cellSize, RowLabel(row.Id));
                        Rect cellsArea = new Rect(rowRect.x + 106f, rowRect.y,
                            Mathf.Max(0f, rowRect.width - 110f), cellSize);
                        for (int i = 0; i < row.Cells.Count; i++)
                        {
                            DrawPawnCell(UiGrid.Cell(cellsArea, i, cellSize, 6f), row.Cells[i],
                                direct, blocked, forcedPieces, pending);
                        }
                    }
                }, true, contentWidth);
        }

        private static void DrawRowLabel(Rect rowRect, float cellSize, string label)
        {
            float lineHeight = Text.LineHeight;
            float y = rowRect.y + Mathf.Max(0f, (cellSize - lineHeight) * 0.5f);
            Widgets.LabelEllipses(new Rect(rowRect.x + 6f, y, 96f, lineHeight), label);
        }


        private Dictionary<ApparelSlotKey, List<Apparel>> BuildPendingCoverage(
            EquipmentCatalogSnapshot catalog)
        {
            Dictionary<ApparelSlotKey, List<Apparel>> result =
                new Dictionary<ApparelSlotKey, List<Apparel>>();
            foreach (Apparel apparel in EquipmentDressTracker.PendingApparel(pawn))
            {
                if (apparel == null
                    || !catalog.Footprints.TryGetValue(apparel.def.defName, out ApparelFootprint? footprint)
                    || footprint == null)
                {
                    continue;
                }
                foreach (ApparelSlotKey cell in footprint.Cells)
                {
                    if (!result.TryGetValue(cell, out List<Apparel>? list))
                    {
                        list = new List<Apparel>();
                        result[cell] = list;
                    }
                    list.Add(apparel);
                }
            }
            return result;
        }

        private void BuildWornCoverage(EquipmentCatalogSnapshot catalog,
            out Dictionary<ApparelSlotKey, List<Apparel>> direct,
            out HashSet<ApparelSlotKey> blocked)
        {
            direct = new Dictionary<ApparelSlotKey, List<Apparel>>();
            blocked = new HashSet<ApparelSlotKey>();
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
                    if (!direct.TryGetValue(cell, out List<Apparel>? list))
                    {
                        list = new List<Apparel>();
                        direct[cell] = list;
                    }
                    list.Add(apparel);
                }
                foreach (ApparelSlotKey cell in footprint.BlockedCells)
                {
                    blocked.Add(cell);
                }
            }
            blocked.ExceptWith(direct.Keys);
        }


        private void OpenCellMenu(ApparelSlotKey cell,
            IReadOnlyDictionary<ApparelSlotKey, List<Apparel>> direct,
            IReadOnlyDictionary<ApparelSlotKey, Apparel> forcedPieces)
        {
            direct.TryGetValue(cell, out List<Apparel>? pieces);
            Apparel? wornPiece = pieces?.FirstOrDefault();
            forcedPieces.TryGetValue(cell, out Apparel? forcedPiece);
            bool forced = forcedPiece != null || IsVanillaForced(wornPiece);
            string target = (wornPiece ?? forcedPiece)?.LabelCap.ToString()
                ?? T("OrderedWork.Equipment.Equipment", "equipment");
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            if (wornPiece != null || forcedPiece != null)
            {
                options.Add(new FloatMenuOption(
                    forced
                        ? string.Format(T("OrderedWork.Equipment.UnlockEquipment", "Unlock {0}"), target)
                        : string.Format(T("OrderedWork.Equipment.LockEquipment", "Lock {0}"), target),
                    delegate
                    {
                        if (forced)
                        {
                            UnlockWorn(wornPiece ?? forcedPiece);
                        }
                        else if (wornPiece != null)
                        {
                            pawn.outfits?.forcedHandler?.SetForced(wornPiece, true);
                            InventoriesChanged();
                        }
                    }));
            }
            options.Add(new FloatMenuOption(
                T("OrderedWork.Equipment.MoveWornToInventory", "Move to inventory"),
                wornPiece != null ? (Action)delegate { RemoveWorn(wornPiece, true); } : null));
            options.Add(new FloatMenuOption(
                T("OrderedWork.Equipment.DropWorn", "Drop on the ground"),
                wornPiece != null ? (Action)delegate { RemoveWorn(wornPiece, false); } : null));
            if (wornPiece != null || forcedPiece != null)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.InfoCard", "Info card"),
                    delegate
                    {
                        Find.WindowStack.Add(new Dialog_InfoCard(wornPiece ?? forcedPiece, null));
                    }));
            }
            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.NoCellActions", "No cell actions."), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void UnlockWorn(Apparel? apparel)
        {
            if (apparel == null)
            {
                return;
            }
            pawn.outfits?.forcedHandler?.SetForced(apparel, false);
            InventoriesChanged();
        }

        private void ApplyToAllWorn(bool toInventory, bool queueOnly = false)
        {
            if (queueOnly)
            {
                Job intent = JobMaker.MakeJob(toInventory
                    ? EquipmentJobDefs.RemoveAllWornStore
                    : EquipmentJobDefs.RemoveAllWornDrop);
                EquipmentDressTracker.Register(pawn, new[] { intent });
                pawn.jobs.jobQueue.EnqueueLast(intent, JobTag.Misc);
                return;
            }

            List<Apparel> worn = pawn.apparel.WornApparel.ToList();
            for (int i = 0; i < worn.Count; i++)
            {
                RemoveWorn(worn[i], toInventory, i == 0);
            }
        }

        private void RemoveWorn(Apparel apparel, bool toInventory, bool prioritize = true)
        {
            EquipmentJobScheduler.CancelFor(pawn, apparel);
            if (IsVanillaForced(apparel))
            {
                pawn.outfits?.forcedHandler?.SetForced(apparel, false);
            }
            if (!EquipmentExecutionService.RemoveWornApparel(pawn, apparel, toInventory, prioritize))
            {
                Messages.Message(
                    T("OrderedWork.Equipment.RemoveWornFailed", "Could not remove the worn item."),
                    MessageTypeDefOf.RejectInput, false);
            }
            InventoriesChanged();
        }

        private void InventoriesChanged()
        {
            equipmentCatalogCache = null;
            equipmentPawnPlanCache = null;
        }

        private static bool IsVanillaForced(Apparel? apparel)
        {
            return apparel != null && apparel.Wearer?.outfits?.forcedHandler?.IsForced(apparel) == true;
        }

        private void DrawPawnCell(Rect rect, ApparelSlotKey cell,
            IReadOnlyDictionary<ApparelSlotKey, List<Apparel>> direct,
            IReadOnlyCollection<ApparelSlotKey> blocked,
            IReadOnlyDictionary<ApparelSlotKey, Apparel> forcedPieces,
            IReadOnlyDictionary<ApparelSlotKey, List<Apparel>> pending)
        {
            bool selected = selectedPawnCells.Contains(cell);
            direct.TryGetValue(cell, out List<Apparel>? pieces);
            bool covered = pieces != null && pieces.Count > 0;
            bool reserved = !covered && blocked.Contains(cell);
            forcedPieces.TryGetValue(cell, out Apparel? forcedPiece);
            Apparel? shown = pieces?.FirstOrDefault() ?? forcedPiece;
            bool forced = forcedPiece != null || IsVanillaForced(shown);
            pending.TryGetValue(cell, out List<Apparel>? pendingPieces);
            Apparel? pendingPiece = pendingPieces?.FirstOrDefault();
            bool hasPending = pendingPiece != null;

            Color fill = covered
                ? UiColors.PreviewFill
                : reserved ? UiColors.PreviewWarningFill : UiColors.Card;
            Widgets.DrawBoxSolid(rect, fill);
            Widgets.DrawBox(rect, 1);
            if (selected)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.SelectionGreen;
                Widgets.DrawBox(rect, 2);
                GUI.color = previous;
            }
            if ((Mouse.IsOver(rect) || rect.Contains(Event.current.mousePosition)) && !selected)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.AvailableHighlight;
                Widgets.DrawBox(UiInset.All(rect, 2f), 2);
                GUI.color = previous;
            }

            if (shown != null)
            {
                float iconSize = Mathf.Max(12f, Mathf.Min(rect.width, rect.height) - 14f);
                Rect iconRect = new Rect(rect.x + (rect.width - iconSize) * 0.5f,
                    rect.y + (rect.height - iconSize) * 0.5f, iconSize, iconSize);
                Widgets.ThingIcon(iconRect, shown, 1f, null, false, 1f, false);
            }
            if (pendingPiece != null)
            {
                float ghostSize = covered
                    ? 14f
                    : Mathf.Max(12f, Mathf.Min(rect.width, rect.height) - 14f);
                float ghostX = covered ? rect.xMax - ghostSize - 2f : rect.x + (rect.width - ghostSize) * 0.5f;
                float ghostY = covered ? rect.yMax - ghostSize - 2f : rect.y + (rect.height - ghostSize) * 0.5f;
                Widgets.ThingIcon(new Rect(ghostX, ghostY, ghostSize, ghostSize),
                    pendingPiece, covered ? 0.55f : 0.35f, null, false, 1f, false);
            }
            if (forced)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.Forced;
                Widgets.DrawBox(rect, 2);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(rect.xMax - 13f, rect.y + 1f, 12f, 12f), "L");
                Text.Font = GameFont.Small;
                GUI.color = previous;
            }
            if (selected)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.SelectionGreen;
                Widgets.DrawBox(UiInset.All(rect, 2f), 2);
                GUI.color = previous;
            }

            string tooltip = CellName(cell);
            if (pieces != null && pieces.Count > 0)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Worn", "Worn") + ": "
                    + string.Join(", ", pieces.Select(value => value.LabelCap.ToString()));
            }
            else if (reserved)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.ReservedByWorn",
                    "Reserved by a worn footprint.");
            }
            if (forced)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Forced", "Forced / locked");
            }
            TooltipHandler.TipRegion(rect, tooltip);

            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && (Mouse.IsOver(rect) || rect.Contains(Event.current.mousePosition)))
            {
                OpenCellMenu(cell, direct, forcedPieces);
                Event.current.Use();
                return;
            }
            if (Widgets.ButtonInvisible(rect))
            {
                bool additive = UiKeyBindings.Shift || UiKeyBindings.Control;
                if (additive)
                {
                    if (!selectedPawnCells.Add(cell))
                    {
                        selectedPawnCells.Remove(cell);
                    }
                }
                else if (selectedPawnCells.Contains(cell))
                {
                    selectedPawnCells.Remove(cell);
                }
                else
                {
                    selectedPawnCells.Clear();
                    selectedPawnCells.Add(cell);
                }
                addableMode = selectedPawnCells.Count > 0
                    ? AddableMode.CellFilter
                    : AddableMode.Wear;
                equipmentAddCandidates = null;
                equipmentAddCacheTick = -1;
            }
        }


        private EquipmentViewLayout GetPawnCellLayout(EquipmentCatalogSnapshot catalog)
        {
            if (equipmentPawnCellLayout == null || equipmentPawnCellLayoutCatalog != catalog)
            {
                string? currentTab = equipmentPawnCellLayout != null
                    && selectedPawnLayerTab >= 0
                    && selectedPawnLayerTab < equipmentPawnCellLayout.Tabs.Count
                        ? equipmentPawnCellLayout.Tabs[selectedPawnLayerTab].Id
                        : null;
                List<ApparelSlotKey> orderedCells = catalog.Cells
                    .OrderBy(cell => LayerOrder(cell.ApparelLayerDefName))
                    .ThenBy(cell => cell.ApparelLayerDefName, StringComparer.Ordinal)
                    .ThenBy(cell => cell.BodyPartGroupDefName, StringComparer.Ordinal)
                    .ToList();
                equipmentPawnCellLayout = EquipmentViewLayout.Build(
                    orderedCells,
                    TabFor,
                    cell => cell.BodyPartGroupDefName);
                equipmentPawnCellLayoutCatalog = catalog;
                int preserved = -1;
                if (currentTab != null)
                {
                    for (int i = 0; i < equipmentPawnCellLayout.Tabs.Count; i++)
                    {
                        if (equipmentPawnCellLayout.Tabs[i].Id == currentTab)
                        {
                            preserved = i;
                            break;
                        }
                    }
                }
                selectedPawnLayerTab = preserved >= 0 ? preserved : 0;
            }
            return equipmentPawnCellLayout;
        }

        private Dictionary<ApparelSlotKey, Apparel> BuildVanillaForcedCellMap(
            EquipmentCatalogSnapshot catalog)
        {
            Dictionary<ApparelSlotKey, Apparel> result =
                new Dictionary<ApparelSlotKey, Apparel>();
            foreach (Apparel apparel in pawn.outfits?.forcedHandler?.ForcedApparel
                ?? new List<Apparel>())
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



    }
}
