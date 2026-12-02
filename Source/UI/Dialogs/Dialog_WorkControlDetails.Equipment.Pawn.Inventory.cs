using System;
using System.Collections.Generic;
using OrderedWork.Data;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
        private void DrawPawnInventory(Rect area, PawnWorkOrder? order,
            EquipmentEffectivePlan? plan)
        {
            if (Event.current.type == EventType.MouseDown)
            {
                ClearExpectedDragState();
            }
            if (equipmentInventoryExpectedView)
            {
                DrawExpectedInventory(area, order, plan);
                return;
            }

            List<InventoryEntry> entries = GetInventoryEntries();
            List<EquipmentDressTracker.PendingInventoryJob> pending =
                EquipmentDressTracker.PendingInventory(pawn);
            Rect viewToggle = new Rect(area.x, area.y, 62f, 20f);
            if (UiButtonBar.Button(viewToggle, T("OrderedWork.Equipment.InventoryView.Actual", "Actual"),
                true, T("OrderedWork.Equipment.InventoryView.ActualTip",
                    "Show what this pawn is carrying right now.")))
            {
                equipmentInventoryExpectedView = true;
                equipmentInventoryExpectedScroll = Vector2.zero;
                ClearExpectedDragState();
            }
            Rect dropAll = new Rect(area.xMax - 70f, area.y, 70f, 20f);
            Rect fillRequired = new Rect(area.xMax - 142f, area.y, 68f, 20f);
            Rect inventoryHeader = new Rect(area.x + 66f, area.y,
                Mathf.Max(0f, area.width - 212f), 22f);
            Widgets.Label(inventoryHeader,
                T("OrderedWork.Equipment.Inventory", "Inventory") + " · " + entries.Count
                + (pending.Count > 0 ? " + " + pending.Count : ""));
            if (Widgets.ButtonInvisible(inventoryHeader))
            {
                ToggleAddableMode(AddableMode.Inventory);
            }
            if (UiButtonBar.Button(fillRequired,
                T("OrderedWork.Equipment.FillRequired", "Fill"),
                true,
                T("OrderedWork.Equipment.FillRequiredTip",
                    "Take only the inventory items required by the current plan.")))
            {
                EquipmentExecutionService.FillRequiredInventory(pawn, order,
                    GetEquipmentCatalog(), GetEquipmentSets());
            }
            if (UiButtonBar.Button(dropAll,
                T("OrderedWork.Equipment.DropAllInventory", "Drop all"),
                entries.Count > 0,
                T("OrderedWork.Equipment.DropAllInventoryTip", "Drop every inventory item.")))
            {
                DropAllInventory(entries);
            }
            Rect list = new Rect(area.x, area.y + 24f, area.width, Mathf.Max(0f, area.height - 24f));
            float gridWidth = Mathf.Max(0f, list.width - 16f);
            Rect gridArea = new Rect(0f, 0f, gridWidth, list.height);
            int columns = UiFlowGrid.Columns(gridArea);
            float size = UiFlowGrid.CellSize(gridArea, columns);
            float contentHeight = UiFlowGrid.ContentHeight(entries.Count + pending.Count + 1, columns, size);
            UiScrollPane.Draw(list, ref equipmentInventoryScroll, contentHeight, inventoryScrollOwner,
                delegate(Rect view)
                {
                    DrawInventoryAddTile(UiFlowGrid.Cell(view, 0, columns, size));
                    for (int i = 0; i < pending.Count; i++)
                    {
                        DrawPendingInventoryCard(
                            UiFlowGrid.Cell(view, 1 + i, columns, size), pending[i]);
                    }
                    for (int i = 0; i < entries.Count; i++)
                    {
                        InventoryEntry entry = entries[i];
                        Rect card = UiFlowGrid.Cell(view, 1 + pending.Count + i, columns, size);
                        if (Mouse.IsOver(card))
                        {
                            windowDragBlocked = true;
                        }
                        string tooltip = (entry.Carried
                                ? T("OrderedWork.Equipment.Carried", "Carried") + ": "
                                : "") + entry.Thing.LabelCap + " x" + entry.Count
                            + "\n" + T("OrderedWork.Equipment.Quality", "Quality") + ": "
                            + QualityLabel(entry.Thing)
                            + "\n" + T("OrderedWork.Equipment.Metadata.Material", "Material") + ": "
                            + (entry.Thing.Stuff?.LabelCap.ToString() ?? "—")
                            + (entry.Thing.def.useHitPoints
                                ? "\n" + T("OrderedWork.Equipment.Durability", "Durability") + ": "
                                    + entry.Thing.HitPoints + "/" + entry.Thing.MaxHitPoints
                                : "");
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition)))
                        {
                            OpenInventoryMenu(entry);
                            Event.current.Use();
                            return;
                        }
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition)))
                        {
                            ToggleAddableMode(AddableMode.Inventory);
                        }

                        bool hovered = Mouse.IsOver(card) || card.Contains(Event.current.mousePosition);
                        Widgets.DrawBoxSolid(card, UiColors.Card);
                        Widgets.DrawBox(card, 1);
                        if (hovered)
                        {
                            Color hoverColor = GUI.color;
                            GUI.color = UiColors.AvailableHighlight;
                            Widgets.DrawBox(card, 2);
                            GUI.color = hoverColor;
                        }
                        Widgets.ThingIcon(card.ContractedBy(4f), entry.Thing, 1f, null, false, 1f, false);
                        Text.Font = GameFont.Tiny;
                        Color previous = GUI.color;
                        GUI.color = UiColors.WarningText;
                        Widgets.Label(new Rect(card.x + 2f, card.yMax - 14f, 30f, 12f),
                            "x" + entry.Count);
                        GUI.color = previous;
                        Text.Font = GameFont.Small;
                    }
                });
        }

        private void DrawInventoryAddTile(Rect card)
        {
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Color previous = GUI.color;
            bool hovered = Mouse.IsOver(card) || card.Contains(Event.current.mousePosition);
            GUI.color = addableMode == AddableMode.Inventory
                ? UiColors.SelectionGreen
                : hovered ? UiColors.AvailableHighlight : Color.white;
            Widgets.DrawBox(card, addableMode == AddableMode.Inventory || hovered ? 2 : 1);
            GUI.color = previous;
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(card, "+");
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            TooltipHandler.TipRegion(card,
                T("OrderedWork.Equipment.AddFromMap", "Add from map"));
            if (Widgets.ButtonInvisible(card))
            {
                ToggleAddableMode(AddableMode.Inventory);
            }
        }

        private void DrawPendingInventoryCard(Rect card,
            EquipmentDressTracker.PendingInventoryJob pending)
        {
            Widgets.DrawBoxSolid(card, UiColors.Card);
            Widgets.DrawBox(card, 1);
            Widgets.ThingIcon(card.ContractedBy(5f), pending.Thing, 0.35f, null, false, 1f, false);
            Text.Font = GameFont.Tiny;
            Color textColor = GUI.color;
            GUI.color = UiColors.WarningText;
            Widgets.Label(new Rect(card.xMax - 28f, card.yMax - 14f, 26f, 12f),
                "+" + pending.Count);
            GUI.color = textColor;
            Text.Font = GameFont.Small;
            TooltipHandler.TipRegion(card,
                T("OrderedWork.Equipment.Incoming", "Incoming") + ": "
                + pending.Thing.LabelCap + " x" + pending.Count);
        }

    }
}
