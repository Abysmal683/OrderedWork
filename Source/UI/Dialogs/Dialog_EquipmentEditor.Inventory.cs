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
    public sealed partial class Dialog_EquipmentEditor
    {
        private bool inventoryPicker;
        private string inventorySearch = "";
        private Vector2 inventoryScroll;
        private readonly object inventoryScrollOwner = new object();

        private void DrawInventory(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                T("OrderedWork.Equipment.Editor.InventoryTitle", "Inventory"));
            if (set == null)
            {
                return;
            }

            Rect list = new Rect(area.x, area.y + 22f, area.width, Mathf.Max(0f, area.height - 22f));
            int count = set.Inventory.Count + 1;
            int columns = UiFlowGrid.Columns(list);
            float size = UiFlowGrid.CellSize(list, columns);
            float contentHeight = UiFlowGrid.ContentHeight(count, columns, size);
            UiScrollPane.Draw(list, ref inventoryScroll, contentHeight, inventoryScrollOwner,
                delegate(Rect view)
                {
                    for (int i = 0; i < set.Inventory.Count; i++)
                    {
                        DrawInventoryCard(view, i, columns, size, set.Inventory[i]);
                    }
                    DrawAddInventoryCard(view, set.Inventory.Count, columns, size);
                }, true, 0f);
        }

        private void DrawInventoryCard(Rect view, int index, int columns, float size, InventoryTarget target)
        {
            Rect card = UiFlowGrid.Cell(view, index, columns, size);
            bool hovered = Mouse.IsOver(card);
            string label = DefLabel(target.DefName);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && card.Contains(Event.current.mousePosition))
            {
                RemoveInventoryTarget(target.DefName);
                Event.current.Use();
                return;
            }

            if (UiCard.Draw(card, label, "x" + target.Expected, false,
                ApparelIconResolver.IconOf(target.DefName),
                hovered ? BuildInventoryTooltip(target.DefName) : null,
                hovered ? UiColors.AvailableHighlight : null))
            {
                metadataState.SelectedDefName = target.DefName;
            }

            Rect minus = new Rect(card.x + 3f, card.yMax - 20f, 20f, 17f);
            Rect plus = new Rect(card.xMax - 23f, card.yMax - 20f, 20f, 17f);
            if (Widgets.ButtonText(minus, "−"))
            {
                ChangeInventory(target.DefName, -1);
            }
            if (Widgets.ButtonText(plus, "+"))
            {
                ChangeInventory(target.DefName, 1);
            }
        }

        private void DrawAddInventoryCard(Rect view, int index, int columns, float size)
        {
            Rect card = UiFlowGrid.Cell(view, index, columns, size);
            if (UiCard.Draw(card, "+", T("OrderedWork.Equipment.Editor.InventoryAdd", "Add item"),
                false, null, T("OrderedWork.Equipment.Editor.InventoryAddTip", "Add an item to this set's inventory.")))
            {
                inventoryPicker = !inventoryPicker;
                weaponPicker = false;
                inventorySearch = "";
            }
        }

        private void ChangeInventory(string defName, int delta)
        {
            if (set == null)
            {
                return;
            }
            InventoryTarget? target = set.Inventory.FirstOrDefault(value =>
                string.Equals(value.DefName, defName, StringComparison.Ordinal));
            if (target == null)
            {
                return;
            }
            target.Expected += delta;
            if (target.Expected <= 0)
            {
                set.Inventory.Remove(target);
                set.ExecutionOrder?.RemoveAll(entry =>
                    entry.Kind == EquipmentEntryKind.InventoryItem && entry.DefName == defName);
            }
            dirty = true;
        }

        private void RemoveInventoryTarget(string defName)
        {
            ChangeInventory(defName, -int.MaxValue);
        }

        private void AssignInventory(string defName)
        {
            if (set == null)
            {
                return;
            }
            InventoryTarget? target = set.Inventory.FirstOrDefault(value =>
                string.Equals(value.DefName, defName, StringComparison.Ordinal));
            if (target == null)
            {
                target = new InventoryTarget { DefName = defName, Expected = 1 };
                set.Inventory.Add(target);
            }
            else
            {
                target.Expected++;
            }
            if (set.ExecutionOrder != null && set.ExecutionOrder.All(entry =>
                    entry.Kind != EquipmentEntryKind.InventoryItem || entry.DefName != defName))
            {
                set.ExecutionOrder.Add(new EquipmentEntry
                {
                    Kind = EquipmentEntryKind.InventoryItem,
                    DefName = defName
                });
            }
            metadataState.SelectedDefName = defName;
            dirty = true;
        }

        private void DrawInventoryCandidates(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                T("OrderedWork.Equipment.Editor.InventoryCandidates", "Choose inventory item"));
            Rect searchRect = new Rect(area.x, area.y + 22f, area.width, 24f);
            inventorySearch = UiSearchField.Draw(searchRect, inventorySearch,
                T("OrderedWork.Equipment.Editor.InventorySearchTip", "Search inventory items."));
            Rect list = new Rect(area.x, area.y + 50f, area.width, Mathf.Max(0f, area.height - 50f));
            string term = (inventorySearch ?? "").Trim();
            List<ThingDef> candidates = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def.EverHaulable && !def.IsCorpse)
                .Where(def => string.IsNullOrEmpty(term)
                    || def.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || def.label.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(def => def.label)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .Take(300)
                .ToList();

            UiScrollPane.Draw(list, ref availableScroll, Mathf.Max(list.height, candidates.Count * 32f + 4f), availableScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, 28f, 4f);
                    foreach (ThingDef def in candidates)
                    {
                        Rect row = rows.Next();
                        bool hovered = Mouse.IsOver(row);
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && row.Contains(Event.current.mousePosition))
                        {
                            AssignInventory(def.defName);
                            Event.current.Use();
                            break;
                        }
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && Event.current.clickCount >= 2 && row.Contains(Event.current.mousePosition))
                        {
                            AssignInventory(def.defName);
                            Event.current.Use();
                            break;
                        }
                        if (UiCard.Draw(row, def.LabelCap, null, false, ApparelIconResolver.IconOf(def.defName),
                            hovered ? BuildInventoryTooltip(def.defName) : null,
                            hovered ? UiColors.AvailableHighlight : null))
                        {
                            metadataState.SelectedDefName = def.defName;
                        }
                    }
                }, true, Mathf.Max(list.width, 280f));
        }

        private string BuildInventoryTooltip(string defName)
        {
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                return defName;
            }
            return def.LabelCap + "\n\n" + def.description
                + "\n\n" + T("OrderedWork.Equipment.Editor.InventoryTooltip", "Left-click select; double-click or right-click add.");
        }
    }
}
