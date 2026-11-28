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
    {        private sealed class InventoryEntry
        {
            public Thing Thing = null!;
            public int Count;
            public string Key = "";
            public bool Carried;

            public bool IsWeapon => Thing is ThingWithComps comp
                && comp.def.equipmentType == EquipmentType.Primary;
        }
        private void DrawPawnInventory(Rect area, PawnWorkOrder? order,
            EquipmentEffectivePlan? plan)
        {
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
            }
            Rect dropAll = new Rect(area.xMax - 70f, area.y, 70f, 20f);
            Rect inventoryHeader = new Rect(area.x + 66f, area.y,
                Mathf.Max(0f, area.width - 140f), 22f);
            Widgets.Label(inventoryHeader,
                T("OrderedWork.Equipment.Inventory", "Inventory") + " · " + entries.Count
                + (pending.Count > 0 ? " + " + pending.Count : ""));
            if (Widgets.ButtonInvisible(inventoryHeader))
            {
                ToggleAddableMode(AddableMode.Inventory);
            }
            if (UiButtonBar.Button(dropAll,
                T("OrderedWork.Equipment.DropAllInventory", "Drop all"),
                entries.Count > 0,
                T("OrderedWork.Equipment.DropAllInventoryTip", "Drop every inventory item.")))
            {
                DropAllInventory(entries);
            }
            foreach (InventoryEntry entry in entries)
            {
                if (!inventoryOrder.Contains(entry.Key))
                {
                    inventoryOrder.Add(entry.Key);
                }
            }
            entries = entries
                .OrderBy(entry => inventoryOrder.IndexOf(entry.Key))
                .ThenBy(entry => entry.Key, StringComparer.Ordinal)
                .ToList();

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
                            dragInventoryDef = entry.Key;
                        }
                        else if (dragInventoryDef != null && Event.current.type == EventType.MouseDrag
                            && (Mouse.IsOver(card) || card.Contains(Event.current.mousePosition))
                            && !string.Equals(dragInventoryDef, entry.Key, StringComparison.Ordinal))
                        {
                            MoveInventoryOrder(dragInventoryDef, entry.Key);
                            dragInventoryDef = entry.Key;
                            Event.current.Use();
                        }
                        else if (Event.current.type == EventType.MouseUp)
                        {
                            dragInventoryDef = null;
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

        private List<InventoryEntry> GetInventoryEntries()
        {
            Dictionary<string, InventoryEntry> result =
                new Dictionary<string, InventoryEntry>(StringComparer.Ordinal);
            IEnumerable<Thing> inventoryThings = pawn.inventory?.innerContainer ?? Enumerable.Empty<Thing>();
            foreach (Thing thing in inventoryThings)
            {
                AddInventoryEntry(result, thing, false);
            }
            Thing? carried = pawn.carryTracker?.CarriedThing;
            if (carried != null)
            {
                AddInventoryEntry(result, carried, true);
            }
            return result.Values
                .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .ToList();
        }

        private static void AddInventoryEntry(Dictionary<string, InventoryEntry> result,
            Thing? thing, bool carried)
        {
            if (thing == null || thing.Destroyed)
            {
                return;
            }
            string quality = thing.TryGetQuality(out QualityCategory value)
                ? QualityUtility.GetLabel(value)
                : "";
            string identity = thing.def.defName + "|" + (thing.Stuff?.defName ?? "") + "|"
                + quality + "|" + (thing.def.stackLimit > 1
                    ? "stack|" + thing.HitPoints
                    : "thing|" + thing.thingIDNumber)
                + "|" + (carried ? "carried" : "inventory");
            if (result.TryGetValue(identity, out InventoryEntry? entry))
            {
                entry.Count += thing.stackCount;
                return;
            }
            result[identity] = new InventoryEntry
            {
                Thing = thing,
                Count = thing.stackCount,
                Key = identity,
                Carried = carried
            };
        }

        private void OpenInventoryMenu(InventoryEntry entry)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            if (entry.IsWeapon)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.EquipInventoryWeapon", "Equip weapon"),
                    delegate
                    {
                        if (!EquipmentExecutionService.EquipFromInventory(pawn,
                                (ThingWithComps)entry.Thing))
                        {
                            Messages.Message(T("OrderedWork.Equipment.InventoryEquipFailed",
                                "Could not equip that inventory weapon."),
                                MessageTypeDefOf.RejectInput, false);
                        }
                    }));
            }
            if (entry.Thing is Apparel apparel)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.EquipInventoryApparel", "Wear apparel"),
                    delegate
                    {
                        if (!EquipmentExecutionService.EquipApparelFromInventory(pawn, apparel))
                        {
                            Messages.Message(T("OrderedWork.Equipment.EquipDirectFailed",
                                "Could not queue the Wear job."),
                                MessageTypeDefOf.RejectInput, false);
                        }
                    }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.WearAndCollect", "Wear and collect replaced"),
                    delegate
                    {
                        if (!EquipmentExecutionService.EquipApparelFromInventory(pawn, apparel, true))
                        {
                            Messages.Message(T("OrderedWork.Equipment.EquipDirectFailed",
                                "Could not queue the Wear job."),
                                MessageTypeDefOf.RejectInput, false);
                        }
                    }));
            }
            CompUsable? usable = entry.Thing.TryGetComp<CompUsable>();
            if (usable != null)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.Use", "Use"),
                    delegate
                    {
                        if (!EquipmentExecutionService.DropInventory(pawn, entry.Thing, 1)
                            || !usable.CanBeUsedBy(pawn, true, true).Accepted)
                        {
                            Messages.Message(T("OrderedWork.Equipment.UseFailed",
                                "Could not use that item."), MessageTypeDefOf.RejectInput, false);
                            return;
                        }
                        usable.TryStartUseJob(pawn, usable.GetExtraTarget(pawn), true);
                    }));
            }
            if (entry.Thing.def.IsIngestible
                && FoodUtility.WillIngestFromInventoryNow(pawn, entry.Thing))
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.Consume", "Consume"),
                    delegate { FoodUtility.IngestFromInventoryNow(pawn, entry.Thing); }));
            }
            options.Add(new FloatMenuOption(
                T("OrderedWork.Equipment.InfoCard", "Info card"),
                delegate
                {
                    Find.WindowStack.Add(new Dialog_InfoCard(entry.Thing, null));
                }));
            if (entry.Count > 1)
            {
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.DropOne", "Drop 1"),
                    delegate { DropEntry(entry, 1); }));
                options.Add(new FloatMenuOption(
                    T("OrderedWork.Equipment.DropX", "Drop X..."),
                    delegate
                    {
                        Find.WindowStack.Add(new Dialog_Slider(
                            amount => string.Format(
                                T("OrderedWork.Equipment.DropXTitle", "Drop {0} x {1}"),
                                amount, entry.Thing.LabelCap),
                            1, entry.Count, amount => DropEntry(entry, amount), entry.Count, 1f));
                    }));
            }
            options.Add(new FloatMenuOption(
                entry.Count > 1
                    ? T("OrderedWork.Equipment.DropAll", "Drop all")
                    : T("OrderedWork.Equipment.DropInventory", "Drop on the ground"),
                delegate { DropEntry(entry, entry.Count); }));
            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption(T("OrderedWork.Equipment.NoActions", "No actions."), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
        private void DropAllInventory(List<InventoryEntry> entries)
        {
            foreach (InventoryEntry entry in entries.ToList())
            {
                DropEntry(entry, entry.Count);
            }
        }

        private void DropEntry(InventoryEntry entry, int count)
        {
            if (!EquipmentExecutionService.DropInventory(pawn, entry.Thing, count))
            {
                Messages.Message(T("OrderedWork.Equipment.DropFailed",
                    "Could not drop the item."), MessageTypeDefOf.RejectInput, false);
            }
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

    }
}
