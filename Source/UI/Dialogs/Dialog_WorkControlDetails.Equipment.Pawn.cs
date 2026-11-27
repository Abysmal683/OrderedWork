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
            public Apparel? Apparel;
            public ThingWithComps? Weapon;
            public bool IsWeapon;
            public string? MaterialDefName;
            public EquipmentCandidateColor Color;
            public List<ApparelSlotKey> Cells = new List<ApparelSlotKey>();
        }

        private readonly HashSet<ApparelSlotKey> selectedPawnCells = new HashSet<ApparelSlotKey>();
        private int selectedPawnLayerTab;
        private bool addableWeaponsMode;
        private string equipmentAddSearch = "";
        private EquipmentViewLayout? equipmentPawnCellLayout;
        private EquipmentCatalogSnapshot? equipmentPawnCellLayoutCatalog;
        private Vector2 equipmentCellsScroll;
        private Vector2 equipmentAddScroll;
        private Vector2 equipmentWeaponsScroll;
        private Vector2 equipmentSummaryScroll;
        private Vector2 equipmentInventoryScroll;
        private readonly object cellsScrollOwner = new object();
        private readonly object addScrollOwner = new object();
        private readonly object weaponsScrollOwner = new object();
        private readonly object summaryScrollOwner = new object();
        private readonly object inventoryScrollOwner = new object();
        private readonly List<string> inventoryOrder = new List<string>();
        private string? dragInventoryDef;
        private List<AddableCandidate>? equipmentAddCandidates;
        private int equipmentAddCacheTick = -1;
        private Pawn? equipmentAddCachePawn;
        private EquipmentEffectivePlan? equipmentAddCachePlan;

        private void ResetPawnWorkspaceState()
        {
            selectedPawnCells.Clear();
            selectedPawnLayerTab = 0;
            addableWeaponsMode = false;
            equipmentAddSearch = "";
            equipmentPawnCellLayout = null;
            equipmentPawnCellLayoutCatalog = null;
            equipmentCellsScroll = Vector2.zero;
            equipmentAddScroll = Vector2.zero;
            equipmentWeaponsScroll = Vector2.zero;
            equipmentSummaryScroll = Vector2.zero;
            equipmentAddCandidates = null;
            equipmentAddCacheTick = -1;
            equipmentAddCachePawn = null;
            equipmentAddCachePlan = null;
        }

        private void DrawPawnHeader(Rect area, PawnWorkOrder? entry, EquipmentEffectivePlan? plan,
            List<EquipmentSet> sets)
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

            float barX = textX + Mathf.Min(210f, Mathf.Max(0f, textWidth * 0.45f));
            float barWidth = Mathf.Max(0f, textWidth - (barX - textX) - 4f);
            if (barWidth > 30f)
            {
                Rect bar = new Rect(barX, area.y + 26f, Mathf.Min(barWidth, 260f), 10f);
                Widgets.DrawBoxSolid(bar, UiColors.Card);
                float ratio = capacity > 0f ? Mathf.Clamp01(gearMass / capacity) : 0f;
                Widgets.DrawBoxSolid(new Rect(bar.x, bar.y, bar.width * ratio, bar.height),
                    ratio >= 1f ? UiColors.WarningText : UiColors.PreviewFill);
                Widgets.DrawBox(bar, 1);
            }
            Widgets.Label(new Rect(textX, area.y + 42f, textWidth, 20f),
                OrderedWorkText.T("OrderedWork.Equipment.Carrying", "Carrying") + ": " + carrying);

            if (area.width > 620f)
            {
                float rightX = area.xMax - 300f;
                WorkTypeSetBinding? active = GetWorkTypeSetBindings(sets)
                    .FirstOrDefault(binding => binding.Active);
                int forcedCount = entry?.equipmentOverrides?.Count(value =>
                    value != null && string.Equals(value.kind, "forced_apparel", StringComparison.Ordinal)) ?? 0;
                int wornCount = pawn.apparel?.WornApparel.Count ?? 0;
                Widgets.Label(new Rect(rightX, area.y, 300f, 20f),
                    OrderedWorkText.T("OrderedWork.Equipment.ActiveWork", "Active Work") + ": "
                    + (active != null
                        ? active.Set.Name + " · " + DefLabel(active.WorkTypeDefName)
                        : "—"));
                Widgets.Label(new Rect(rightX, area.y + 22f, 300f, 20f),
                    OrderedWorkText.T("OrderedWork.Equipment.Worn", "Worn") + ": " + wornCount
                    + "  ·  " + OrderedWorkText.T("OrderedWork.Equipment.ForcedShort", "Forced") + ": "
                    + forcedCount);
                Widgets.Label(new Rect(rightX, area.y + 42f, 300f, 20f),
                    OrderedWorkText.T("OrderedWork.Equipment.PlanPieces", "Plan pieces") + ": "
                    + (plan?.ByCell.Count ?? 0));
            }
        }

        private void DrawPawnWeapons(Rect area, EquipmentEffectivePlan? plan)
        {
            UiRows rows = new UiRows(area, 22f, 4f);
            Rect header = rows.Next(22f);
            Widgets.Label(header,
                T("OrderedWork.Equipment.WeaponsEquipables", "Weapons & equipables"));

            ThingWithComps? primary = pawn.equipment?.Primary;
            List<ThingWithComps> pendingEquip = EquipmentDressTracker.PendingEquip(pawn);
            ThingWithComps? pendingWeapon = pendingEquip.FirstOrDefault();
            string planned = plan?.PrimaryEquipmentDefName != null
                ? DefLabel(plan.PrimaryEquipmentDefName)
                : "";
            string primarySub = primary != null
                ? ThingDetails(primary)
                : pendingWeapon != null
                    ? T("OrderedWork.Equipment.Equipping", "Equipping") + ": " + pendingWeapon.LabelCap
                    : (!string.IsNullOrWhiteSpace(planned)
                        ? T("OrderedWork.Equipment.Planned", "Planned") + ": " + planned
                        : T("OrderedWork.Equipment.None", "None"));
            string primaryTooltip = T("OrderedWork.Equipment.PrimaryTip",
                    "Current primary weapon/tool. Click to filter Addable to map weapons.")
                + (string.IsNullOrWhiteSpace(planned) ? "" : "\n" + T("OrderedWork.Equipment.Planned", "Planned") + ": " + planned)
                + (pendingWeapon == null ? "" : "\n" + T("OrderedWork.Equipment.Equipping", "Equipping") + ": " + pendingWeapon.LabelCap);
            Rect primaryRow = rows.Next(UiCard.RowHeight(true));
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && (Mouse.IsOver(primaryRow) || primaryRow.Contains(Event.current.mousePosition)))
            {
                OpenPrimaryMenu(primary);
                Event.current.Use();
                return;
            }
            if (UiCard.Draw(primaryRow, T("OrderedWork.Equipment.PrimaryWeapon", "Primary weapon"),
                primarySub, addableWeaponsMode, primary?.def.uiIcon, primaryTooltip))
            {
                addableWeaponsMode = true;
                selectedPawnCells.Clear();
            }
            if (pendingWeapon?.def.uiIcon != null)
            {
                Color previous = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, primary == null ? 0.35f : 0.55f);
                float ghostSize = primary == null
                    ? Mathf.Max(12f, Mathf.Min(primaryRow.width, primaryRow.height) - 14f)
                    : 14f;
                float ghostX = primary == null
                    ? primaryRow.x + 10f
                    : primaryRow.xMax - ghostSize - 4f;
                float ghostY = primary == null
                    ? primaryRow.y + (primaryRow.height - ghostSize) * 0.5f
                    : primaryRow.yMax - ghostSize - 3f;
                GUI.DrawTexture(new Rect(ghostX, ghostY, ghostSize, ghostSize),
                    pendingWeapon.def.uiIcon, ScaleMode.ScaleToFit, true);
                GUI.color = previous;
            }
        }

        private void DrawPawnInventory(Rect area)
        {
            List<IGrouping<string, Thing>> groups = GetInventoryGroups();
            List<EquipmentDressTracker.PendingInventoryJob> pending =
                EquipmentDressTracker.PendingInventory(pawn);
            Widgets.Label(new Rect(area.x, area.y, area.width, 22f),
                T("OrderedWork.Equipment.Inventory", "Inventory") + " · " + groups.Count
                + (pending.Count > 0 ? " + " + pending.Count : ""));
            if (groups.Count == 0 && pending.Count == 0)
            {
                Widgets.Label(new Rect(area.x, area.y + 26f, area.width, 22f), "—");
                return;
            }
            if (inventoryOrder.Count == 0)
            {
                foreach (IGrouping<string, Thing> group in groups)
                {
                    inventoryOrder.Add(group.Key);
                }
            }
            foreach (IGrouping<string, Thing> group in groups)
            {
                if (!inventoryOrder.Contains(group.Key))
                {
                    inventoryOrder.Add(group.Key);
                }
            }
            groups = groups
                .OrderBy(group => inventoryOrder.IndexOf(group.Key))
                .ThenBy(group => group.Key, StringComparer.Ordinal)
                .ToList();

            Rect list = new Rect(area.x, area.y + 24f, area.width, Mathf.Max(0f, area.height - 24f));
            float gridWidth = Mathf.Max(0f, list.width - 16f);
            Rect gridArea = new Rect(0f, 0f, gridWidth, list.height);
            int columns = UiFlowGrid.Columns(gridArea);
            float size = UiFlowGrid.CellSize(gridArea, columns);
            float contentHeight = UiFlowGrid.ContentHeight(groups.Count + pending.Count, columns, size);
            UiScrollPane.Draw(list, ref equipmentInventoryScroll, contentHeight, inventoryScrollOwner,
                delegate(Rect view)
                {
                    for (int i = 0; i < groups.Count; i++)
                    {
                        IGrouping<string, Thing> group = groups[i];
                        Rect card = UiFlowGrid.Cell(view, i, columns, size);
                        Thing first = group.First();
                        bool hasWeapon = group.Any(thing => thing is ThingWithComps comp
                            && comp.def.equipmentType == EquipmentType.Primary);
                        string tooltip = first.LabelCap + " x" + group.Sum(thing => thing.stackCount)
                            + (hasWeapon
                                ? "\n" + T("OrderedWork.Equipment.InventoryWeaponTip",
                                    "Right-click to equip exactly one weapon from inventory.")
                                : "");
                        if (hasWeapon
                            && Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition)))
                        {
                            ThingWithComps? weapon = group.OfType<ThingWithComps>()
                                .FirstOrDefault(thing => thing.def.equipmentType == EquipmentType.Primary);
                            if (weapon != null
                                && !EquipmentExecutionService.EquipFromInventory(pawn, weapon))
                            {
                                Messages.Message(T("OrderedWork.Equipment.InventoryEquipFailed",
                                    "Could not equip that inventory weapon."),
                                    MessageTypeDefOf.RejectInput, false);
                            }
                            Event.current.Use();
                            return;
                        }
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition)))
                        {
                            dragInventoryDef = group.Key;
                        }
                        else if (dragInventoryDef != null && Event.current.type == EventType.MouseDrag
                            && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition))
                            && !string.Equals(dragInventoryDef, group.Key, StringComparison.Ordinal))
                        {
                            MoveInventoryOrder(dragInventoryDef, group.Key);
                            dragInventoryDef = group.Key;
                            Event.current.Use();
                        }
                        else if (Event.current.type == EventType.MouseUp)
                        {
                            dragInventoryDef = null;
                        }

                        bool hovered = Mouse.IsOver(card) || card.Contains(Event.current.mousePosition);
                        UiCard.Draw(card, "", null, false, first.def.uiIcon, tooltip,
                            hovered ? UiColors.AvailableHighlight : null, null, true);
                        Text.Font = GameFont.Tiny;
                        Color previous = GUI.color;
                        GUI.color = UiColors.WarningText;
                        Widgets.Label(new Rect(card.xMax - 26f, card.yMax - 14f, 24f, 12f),
                            "x" + group.Sum(thing => thing.stackCount));
                        GUI.color = previous;
                        Text.Font = GameFont.Small;
                    }
                });
        }

        private List<IGrouping<string, Thing>> GetInventoryGroups()
        {
            IEnumerable<Thing> inventoryThings = pawn.inventory?.innerContainer ?? Enumerable.Empty<Thing>();
            Thing? carried = pawn.carryTracker?.CarriedThing;
            if (carried != null)
            {
                inventoryThings = inventoryThings.Concat(new[] { carried });
            }
            return inventoryThings
                .Where(thing => thing != null)
                .GroupBy(thing => thing.def.defName, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .ToList();
        }

        private void MoveInventoryOrder(string from, string to)
        {
            int fromIndex = inventoryOrder.IndexOf(from);
            int toIndex = inventoryOrder.IndexOf(to);
            if (fromIndex < 0 || toIndex < 0 || fromIndex == toIndex)
            {
                return;
            }
            string value = inventoryOrder[fromIndex];
            inventoryOrder.RemoveAt(fromIndex);
            inventoryOrder.Insert(toIndex, value);
        }

        private void OpenPrimaryMenu(ThingWithComps? primary)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            if (primary != null)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.MovePrimaryToInventory", "Move to inventory"),
                    delegate
                    {
                        if (!EquipmentExecutionService.DropPrimary(pawn, true))
                        {
                            Messages.Message(T("OrderedWork.Equipment.PrimaryActionFailed",
                                "Could not move the primary weapon."), MessageTypeDefOf.RejectInput, false);
                        }
                    }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.DropPrimary", "Drop on the ground"),
                    delegate
                    {
                        if (!EquipmentExecutionService.DropPrimary(pawn, false))
                        {
                            Messages.Message(T("OrderedWork.Equipment.PrimaryActionFailed",
                                "Could not drop the primary weapon."), MessageTypeDefOf.RejectInput, false);
                        }
                    }));
            }
            else
            {
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.None", "None"), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void DrawPawnSummary(Rect area, EquipmentCatalogSnapshot catalog)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 22f),
                T("OrderedWork.Equipment.CurrentSummary", "Current summary"));
            Rect list = new Rect(area.x, area.y + 28f, area.width, Mathf.Max(0f, area.height - 28f));
            List<EquipmentSummaryRow> summary = EquipmentSummaryBuilder.BuildActual(pawn, catalog);
            if (summary.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.NoSummary", "No worn gear."));
                return;
            }

            float rowHeight = UiCard.RowHeight(true);
            int sections = summary.Select(row => row.Section).Distinct(StringComparer.Ordinal).Count();
            float contentHeight = sections * 20f + summary.Count * (rowHeight + 4f) + 6f;
            UiScrollPane.Draw(list, ref equipmentSummaryScroll,
                Mathf.Max(list.height, contentHeight), summaryScrollOwner, delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, rowHeight, 4f);
                    string section = "";
                    foreach (EquipmentSummaryRow row in summary)
                    {
                        if (!string.Equals(section, row.Section, StringComparison.Ordinal))
                        {
                            section = row.Section;
                            Widgets.Label(rows.Next(20f), SummarySectionLabel(section));
                        }
                        Rect rowRect = rows.Next();
                        Texture2D? icon = row.IconDefName != null
                            ? ApparelIconResolver.IconOf(row.IconDefName)
                            : null;
                        UiCard.Draw(rowRect, row.Label, row.SubLabel, false, icon, row.Tooltip,
                            null, null, false, row.TextColor);
                    }
                });
        }


        private void DrawPawnCells(Rect area, EquipmentCatalogSnapshot catalog)
        {
            Rect header = new Rect(area.x, area.y, area.width, 22f);
            Widgets.Label(new Rect(header.x, header.y, 48f, header.height),
                T("OrderedWork.Equipment.Cells", "Cells"));
            TooltipHandler.TipRegion(new Rect(header.x, header.y, 48f, header.height),
                T("OrderedWork.Equipment.CellsLegendWorn",
                    "Green: covered by worn equipment. Yellow: reserved/blocked by a worn footprint. Gray: empty. L: vanilla forced. Click selects; Shift/Ctrl toggles; right-click acts on the worn item."));
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(header, SelectedCellsLabel());
            Text.Anchor = TextAnchor.UpperLeft;

            EquipmentViewLayout layout = GetPawnCellLayout(catalog);
            if (layout.Tabs.Count == 0)
            {
                Widgets.Label(new Rect(area.x, area.y + 28f, area.width, 24f),
                    T("OrderedWork.Equipment.NoCells", "No apparel cells."));
                return;
            }

            selectedPawnLayerTab = Mathf.Clamp(selectedPawnLayerTab, 0, layout.Tabs.Count - 1);
            EquipmentViewTab selectedTab = layout.Tabs[selectedPawnLayerTab];
            Rect combo = new Rect(area.x + 52f, area.y,
                Mathf.Min(190f, Mathf.Max(80f, area.width - 70f)), 22f);
            if (UiButtonBar.Button(combo, TabLabel(selectedTab.Id), true,
                T("OrderedWork.Equipment.ChooseLayer", "Choose the layer group.")))
            {
                List<FloatMenuOption> options = new List<FloatMenuOption>();
                for (int i = 0; i < layout.Tabs.Count; i++)
                {
                    int index = i;
                    options.Add(new FloatMenuOption(TabLabel(layout.Tabs[i].Id), delegate
                    {
                        selectedPawnLayerTab = index;
                        selectedPawnCells.Clear();
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(options));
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

        private void RemoveWorn(Apparel apparel, bool toInventory)
        {
            EquipmentDressTracker.CancelFor(pawn, apparel);
            if (IsVanillaForced(apparel))
            {
                pawn.outfits?.forcedHandler?.SetForced(apparel, false);
            }
            if (!EquipmentExecutionService.RemoveWornApparel(pawn, apparel, toInventory))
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
            Widgets.DrawBox(rect, selected ? 2 : 1);
            if (Mouse.IsOver(rect) && !selected)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.AvailableHighlight;
                Widgets.DrawBox(UiInset.All(rect, 2f), 2);
                GUI.color = previous;
            }

            if (shown?.def.uiIcon != null)
            {
                float iconSize = Mathf.Max(12f, Mathf.Min(rect.width, rect.height) - 14f);
                GUI.DrawTexture(new Rect(rect.x + (rect.width - iconSize) * 0.5f,
                    rect.y + (rect.height - iconSize) * 0.5f, iconSize, iconSize), shown.def.uiIcon,
                    ScaleMode.ScaleToFit, true);
            }
            if (pendingPiece?.def.uiIcon != null)
            {
                Color previous = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, covered ? 0.55f : 0.35f);
                float ghostSize = covered
                    ? 14f
                    : Mathf.Max(12f, Mathf.Min(rect.width, rect.height) - 14f);
                float ghostX = covered ? rect.xMax - ghostSize - 2f : rect.x + (rect.width - ghostSize) * 0.5f;
                float ghostY = covered ? rect.yMax - ghostSize - 2f : rect.y + (rect.height - ghostSize) * 0.5f;
                GUI.DrawTexture(new Rect(ghostX, ghostY, ghostSize, ghostSize),
                    pendingPiece.def.uiIcon, ScaleMode.ScaleToFit, true);
                GUI.color = previous;
            }
            if (forced)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.WarningText;
                Widgets.DrawBox(rect, 2);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(rect.xMax - 13f, rect.y + 1f, 12f, 12f), "L");
                Text.Font = GameFont.Small;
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
                addableWeaponsMode = false;
                bool additive = Event.current.shift || Event.current.control;
                if (additive)
                {
                    if (!selectedPawnCells.Add(cell))
                    {
                        selectedPawnCells.Remove(cell);
                    }
                }
                else if (!(selectedPawnCells.Count == 1 && selectedPawnCells.Contains(cell)))
                {
                    selectedPawnCells.Clear();
                    selectedPawnCells.Add(cell);
                }
            }
        }


        private EquipmentViewLayout GetPawnCellLayout(EquipmentCatalogSnapshot catalog)
        {
            if (equipmentPawnCellLayout == null || equipmentPawnCellLayoutCatalog != catalog)
            {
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
                selectedPawnLayerTab = 0;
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

        private void DrawAddable(Rect area, EquipmentEffectivePlan? plan, EquipmentCatalogSnapshot catalog)
        {
            Rect header = new Rect(area.x, area.y, area.width, 22f);
            Widgets.Label(header, OrderedWorkText.T("OrderedWork.Equipment.Addable", "Addable"));
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(header, AddableContextLabel());
            Text.Anchor = TextAnchor.UpperLeft;

            Rect searchRect = new Rect(area.x, area.y + 26f, area.width, 24f);
            equipmentAddSearch = UiSearchField.Draw(searchRect, equipmentAddSearch,
                OrderedWorkText.T("OrderedWork.Equipment.AddSearchTip",
                    "Search apparel, weapons or materials."));

            Rect list = new Rect(area.x, area.y + 54f, area.width, Mathf.Max(0f, area.height - 54f));
            List<AddableCandidate> candidates = GetAddableCandidates(plan, catalog);
            if (addableWeaponsMode)
            {
                candidates = candidates
                    .Where(candidate => candidate.IsWeapon)
                    .ToList();
            }
            else if (selectedPawnCells.Count > 0)
            {
                candidates = candidates
                    .Where(candidate => !candidate.IsWeapon)
                    .Where(candidate => candidate.Cells.Any(selectedPawnCells.Contains))
                    .ToList();
            }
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
                    "No available copies."));
                return;
            }

            float rowHeight = UiCard.RowHeight(true);
            UiScrollPane.Draw(list, ref equipmentAddScroll,
                Mathf.Max(list.height, candidates.Count * (rowHeight + 4f) + 4f), addScrollOwner,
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
                        Texture2D? icon = candidate.IsWeapon
                            ? candidate.Weapon?.def.uiIcon
                            : ApparelIconResolver.IconOf(candidate.DefName);
                        if (UiCard.Draw(row, candidate.Label, candidate.Details, false,
                            icon, tooltip, null, null, !blocked, tint))
                        {
                            EquipCandidate(candidate);
                        }
                    }
                });
        }

        private List<AddableCandidate> GetAddableCandidates(EquipmentEffectivePlan? plan,
            EquipmentCatalogSnapshot catalog)
        {
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (equipmentAddCandidates != null && equipmentAddCachePawn == pawn
                && ReferenceEquals(equipmentAddCachePlan, plan)
                && tick - equipmentAddCacheTick < 60)
            {
                return equipmentAddCandidates;
            }

            List<AddableCandidate> result = new List<AddableCandidate>();
            foreach (KeyValuePair<string, ApparelFootprint> pair in catalog.Footprints)
            {
                ApparelFootprint footprint = pair.Value;
                if (footprint == null || footprint.Cells.Count == 0)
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
                    Apparel = copy,
                    Color = evaluation.Color,
                    Cells = new List<ApparelSlotKey>(footprint.Cells)
                });
            }

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def.category == ThingCategory.Item
                    && def.equipmentType == EquipmentType.Primary))
            {
                ThingWithComps? weapon = EquipmentStockService.FindAvailableEquipment(
                    pawn, def.defName, null, false);
                if (weapon == null)
                {
                    continue;
                }
                string details = ThingDetails(weapon);
                result.Add(new AddableCandidate
                {
                    DefName = def.defName,
                    Label = def.LabelCap.ToString(),
                    Details = details,
                    Tooltip = def.LabelCap + "\n" + details,
                    Weapon = weapon,
                    IsWeapon = true,
                    MaterialDefName = weapon.Stuff?.defName,
                    Color = plan != null
                        && string.Equals(plan.PrimaryEquipmentDefName, def.defName, StringComparison.Ordinal)
                        ? EquipmentCandidateColor.Green
                        : EquipmentCandidateColor.Gray
                });
            }

            equipmentAddCandidates = result
                .OrderBy(candidate => CandidateRank(candidate.Color))
                .ThenBy(candidate => candidate.Label, StringComparer.OrdinalIgnoreCase)
                .Take(200)
                .ToList();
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
            bool valid = candidate.IsWeapon
                ? candidate.Weapon != null && !candidate.Weapon.Destroyed && candidate.Weapon.Spawned
                : candidate.Apparel != null && !candidate.Apparel.Destroyed
                    && candidate.Apparel.Wearer == null;
            if (!valid)
            {
                equipmentAddCandidates = null;
                Messages.Message(
                    OrderedWorkText.T("OrderedWork.Equipment.CopyUnavailable",
                        "That copy is no longer available."),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            bool queued = candidate.IsWeapon
                ? EquipmentExecutionService.EquipPrimaryNow(pawn, candidate.Weapon!)
                : EquipmentExecutionService.EquipApparelNow(pawn, candidate.Apparel!);
            if (!queued)
            {
                Messages.Message(
                    candidate.IsWeapon
                        ? OrderedWorkText.T("OrderedWork.Equipment.EquipWeaponFailed",
                            "Could not queue the Equip job.")
                        : OrderedWorkText.T("OrderedWork.Equipment.EquipDirectFailed",
                            "Could not queue the Wear job."),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            equipmentAddCandidates = null;
            Messages.Message(
                string.Format(candidate.IsWeapon
                        ? OrderedWorkText.T("OrderedWork.Equipment.EquipWeaponQueued",
                            "Queued Equip for {0}.")
                        : OrderedWorkText.T("OrderedWork.Equipment.EquipDirectQueued",
                            "Queued Wear for {0}."),
                    candidate.Label),
                MessageTypeDefOf.TaskCompletion, false);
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
            parts.Add(thing.HitPoints + "/" + thing.MaxHitPoints);
            return string.Join(" · ", parts);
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

        private string AddableContextLabel()
        {
            if (addableWeaponsMode)
            {
                return T("OrderedWork.Equipment.Weapons", "Weapons");
            }
            if (selectedPawnCells.Count == 0)
            {
                return T("OrderedWork.Equipment.AllItems", "All items");
            }
            return SelectedCellsLabel();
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
