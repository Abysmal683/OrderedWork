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
        private string inventorySearch = "";
        private Vector2 inventoryScroll;
        private Vector2 inventoryLocalScroll;
        private readonly object inventoryScrollOwner = new object();
        private readonly object inventoryLocalScrollOwner = new object();
        private bool windowDragBlocked;
        private readonly UiDragState inventoryLocalDrag = new UiDragState("inventory-local");
        private readonly UiDragState inventoryCardDrag = new UiDragState("inventory-card");
        private bool inventoryCardDropHandled;

        private void ClearInventoryDragState()
        {
            equipmentDrag.Cancel();
            inventoryLocalDrag.Cancel();
            inventoryCardDrag.Cancel();
            addedGlobalDrag.Cancel();
            addedLocalCellDrag.Cancel();
            addedLocalWeaponDrag.Cancel();
            addedLocalGroupDrag.Cancel();
            addedLocalGroupHeaderDrag.Cancel();
            addedLocalGroupCell = null;
        }

        private void BlockWindowDragOver(Rect rect)
        {
            if (Mouse.IsOver(rect))
            {
                windowDragBlocked = true;
            }
        }


        private void DrawInventory(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                T("OrderedWork.Equipment.Editor.InventoryTitle", "Inventory"));
            if (set == null)
            {
                return;
            }

            if (inventoryPicker)
            {
                Color old = GUI.color;
                GUI.color = UiColors.SelectionGreen;
                Widgets.DrawBox(new Rect(area.x - 2f, area.y - 2f, area.width + 4f, area.height + 4f), 2);
                GUI.color = old;
            }
            Rect list = new Rect(area.x, area.y + 22f, area.width, Mathf.Max(0f, area.height - 22f));
            List<InventoryTarget> targets = InventoryTargetsInExecutionOrder();
            inventoryCardDropHandled = false;
            if (Event.current.type == EventType.MouseUp
                && inventoryCardDrag.Complete(out int sourceCard, out int targetCard,
                    out string? sourceCardKey, out string? targetCardKey,
                    out bool beforeCard))
            {
                inventoryCardDropHandled = true;
                ApplyInventoryCardDrop(targets, sourceCard, targetCard,
                    sourceCardKey, targetCardKey, beforeCard);
            }
            int count = targets.Count + 1;
            // Reserve the vertical gutter while laying out cards so they never sit under the bar.
            float gridWidth = Mathf.Max(0f, list.width - 16f);
            Rect gridArea = new Rect(0f, 0f, gridWidth, list.height);
            int columns = UiFlowGrid.Columns(gridArea);
            float size = UiFlowGrid.CellSize(gridArea, columns);
            float contentHeight = UiFlowGrid.ContentHeight(count, columns, size);
            UiScrollPane.Draw(list, ref inventoryScroll, contentHeight, inventoryScrollOwner,
                delegate(Rect view)
                {
                    for (int i = 0; i < targets.Count; i++)
                    {
                        DrawInventoryCard(view, i, columns, size, targets[i]);
                    }
                    DrawAddInventoryCard(view, targets.Count, columns, size);
                }, true, 0f, false, inventoryCardDrag.IsAny);
            DrawInventoryCardGhost();
        }

        private void DrawInventoryCardGhost()
        {
            if (!inventoryCardDrag.Active || string.IsNullOrEmpty(inventoryCardDrag.SourceKey))
            {
                return;
            }
            string defName = inventoryCardDrag.SourceKey!;
            UiDragGhost.DrawFloating(ApparelIconResolver.IconOf(defName),
                DefLabel(defName), Event.current.mousePosition);
        }

        private void ApplyInventoryCardDrop(List<InventoryTarget> targets,
            int sourceIndex, int targetIndex, string? sourceKey, string? targetKey,
            bool before)
        {
            if (set?.ExecutionOrder == null || sourceIndex < 0 || targetIndex < 0
                || sourceIndex >= targets.Count || targetIndex >= targets.Count)
            {
                return;
            }
            string sourceDef = string.IsNullOrEmpty(sourceKey)
                ? targets[sourceIndex].DefName
                : sourceKey;
            string targetDef = string.IsNullOrEmpty(targetKey)
                ? targets[targetIndex].DefName
                : targetKey;
            string? execKey = InventoryExecutionKey(sourceDef);
            EquipmentEntry? targetEntry = set.ExecutionOrder.FirstOrDefault(value =>
                value != null && value.Kind == EquipmentEntryKind.InventoryItem
                && string.Equals(value.DefName, targetDef, StringComparison.Ordinal));
            if (execKey == null || targetEntry == null)
            {
                return;
            }
            int sourceExec = set.ExecutionOrder.FindIndex(value => value != null
                && value.Key == execKey);
            int targetExec = set.ExecutionOrder.IndexOf(targetEntry);
            if (!before) targetExec++;
            if (sourceExec >= 0 && sourceExec < targetExec) targetExec--;
            bool moved = EquipmentSetEditing.MoveExecutionEntry(set, execKey, targetExec);
            if (moved)
            {
                dirty = true;
            }
            Log.Message("[OrderedWork][RowDrag:inventory-card] apply moved=" + moved
                + " source=" + sourceDef + ":" + sourceExec
                + " target=" + targetDef + ":" + targetExec
                + " before=" + before);
        }

        private List<InventoryTarget> InventoryTargetsInExecutionOrder()
        {
            List<InventoryTarget> result = new List<InventoryTarget>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            if (set?.ExecutionOrder != null)
            {
                foreach (EquipmentEntry entry in set.ExecutionOrder)
                {
                    if (entry == null || entry.Kind != EquipmentEntryKind.InventoryItem
                        || !seen.Add(entry.DefName))
                    {
                        continue;
                    }
                    InventoryTarget? target = set.Inventory.FirstOrDefault(value =>
                        string.Equals(value.DefName, entry.DefName, StringComparison.Ordinal));
                    if (target != null)
                    {
                        result.Add(target);
                    }
                }
            }
            if (set?.Inventory != null)
            {
                foreach (InventoryTarget target in set.Inventory)
                {
                    if (target != null && seen.Add(target.DefName))
                    {
                        result.Add(target);
                    }
                }
            }
            return result;
        }

        private string? InventoryExecutionKey(string defName)
        {
            return set?.ExecutionOrder?.FirstOrDefault(value => value != null
                && value.Kind == EquipmentEntryKind.InventoryItem
                && string.Equals(value.DefName, defName, StringComparison.Ordinal))?.Key;
        }

        private void MoveInventoryCardTo(string fromDefName, string toDefName)
        {
            if (set?.ExecutionOrder == null
                || string.Equals(fromDefName, toDefName, StringComparison.Ordinal))
            {
                return;
            }
            string? fromKey = InventoryExecutionKey(fromDefName);
            EquipmentEntry? target = set.ExecutionOrder.FirstOrDefault(value => value != null
                && value.Kind == EquipmentEntryKind.InventoryItem
                && string.Equals(value.DefName, toDefName, StringComparison.Ordinal));
            if (fromKey == null || target == null)
            {
                return;
            }
            if (EquipmentSetEditing.MoveExecutionEntry(set, fromKey,
                    set.ExecutionOrder.IndexOf(target)))
            {
                dirty = true;
            }
        }

        private void DrawInventoryCard(Rect view, int index, int columns, float size, InventoryTarget target)
        {
            Rect card = UiFlowGrid.Cell(view, index, columns, size);
            BlockWindowDragOver(card);
            bool hovered = Mouse.IsOver(card);
            bool isTarget = inventoryCardDrag.IsTarget(index);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && Mouse.IsOver(card))
            {
                RemoveInventoryTarget(target.DefName);
                Event.current.Use();
                return;
            }

            UiCard.Draw(card, "", null, false,
                ApparelIconResolver.IconOf(target.DefName),
                hovered && !inventoryCardDrag.Active
                    ? BuildInventoryTooltip(target.DefName) : null,
                isTarget ? UiColors.SelectionGreen
                    : (hovered ? UiColors.AvailableHighlight : null),
                null, false);

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperRight;
            Color oldColor = GUI.color;
            GUI.color = UiColors.WarningText;
            Widgets.Label(new Rect(card.x + 2f, card.y + 1f, Mathf.Max(0f, card.width - 4f), 14f),
                target.Expected.ToString());
            GUI.color = oldColor;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            Rect minus = new Rect(card.x + 3f, card.yMax - 20f, 20f, 17f);
            Rect plus = new Rect(card.xMax - 23f, card.yMax - 20f, 20f, 17f);
            bool overControls = Mouse.IsOver(minus) || Mouse.IsOver(plus);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                && Mouse.IsOver(card) && !overControls && !inventoryCardDrag.IsAny)
            {
                inventoryCardDrag.Begin(index, target.DefName, Event.current.mousePosition);
            }
            else if (inventoryCardDrag.IsAny && Mouse.IsOver(card)
                && index != inventoryCardDrag.SourceIndex)
            {
                inventoryCardDrag.Hover(index, target.DefName,
                    Event.current.mousePosition.x < card.center.x,
                    Event.current.mousePosition);
            }
            if (isTarget)
            {
                UiDragGhost.DrawVerticalInsertion(card, inventoryCardDrag.TargetBefore);
            }

            int step = UiQuantityStep.Current();
            TooltipHandler.TipRegion(minus, T("OrderedWork.Equipment.QuantityStepTip",
                "Shift x10 · Ctrl x100 · Ctrl+Shift x1000."));
            TooltipHandler.TipRegion(plus, T("OrderedWork.Equipment.QuantityStepTip",
                "Shift x10 · Ctrl x100 · Ctrl+Shift x1000."));
            if (Widgets.ButtonText(minus, "−"))
            {
                ChangeInventory(target.DefName, -step);
                return;
            }
            if (Widgets.ButtonText(plus, "+"))
            {
                ChangeInventory(target.DefName, step);
                return;
            }
            if (Event.current.type == EventType.MouseUp && !inventoryCardDrag.Active
                && !inventoryCardDropHandled && Mouse.IsOver(card))
            {
                OpenInventoryCardContext(target);
                Event.current.Use();
            }
        }

        private void OpenInventoryCardContext(InventoryTarget target)
        {
            metadataState.SelectedDefName = target.DefName;
            if (context.IsInventory)
            {
                context.ClearSelection(true);
                return;
            }
            EquipmentEntry? entry = set?.ExecutionOrder?.FirstOrDefault(value =>
                value != null && value.Kind == EquipmentEntryKind.InventoryItem
                && value.DefName == target.DefName);
            EnterInventoryContext(entry, target.DefName);
        }

        private void DrawAddInventoryCard(Rect view, int index, int columns, float size)
        {
            Rect card = UiFlowGrid.Cell(view, index, columns, size);
            if (UiCard.Draw(card, "+", null,
                false, null, T("OrderedWork.Equipment.Editor.InventoryAddTip", "Add an item to this set's inventory.")))
            {
                ToggleInventoryContext();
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

        private void ApplyInventoryLocalDrop(List<EquipmentEntry> entries,
            int sourceIndex, int targetIndex, bool before)
        {
            if (set == null || sourceIndex < 0 || targetIndex < 0
                || sourceIndex >= entries.Count || targetIndex >= entries.Count)
            {
                return;
            }
            EquipmentEntry sourceEntry = entries[sourceIndex];
            EquipmentEntry targetEntry = entries[targetIndex];
            int sourceExec = set.ExecutionOrder.IndexOf(sourceEntry);
            int targetExec = set.ExecutionOrder.IndexOf(targetEntry);
            if (sourceExec < 0 || targetExec < 0)
            {
                return;
            }
            if (!before)
            {
                targetExec++;
            }
            if (sourceExec < targetExec)
            {
                targetExec--;
            }
            if (EquipmentSetEditing.MoveExecutionEntry(set, sourceEntry.Key, targetExec))
            {
                dirty = true;
            }
        }

        private void DrawAddedLocalInventory(Rect list)
        {
            if (set == null)
            {
                return;
            }
            string term = (addedSearch ?? "").Trim();
            List<EquipmentEntry> entries = set.ExecutionOrder
                .Where(entry => entry?.Kind == EquipmentEntryKind.InventoryItem)
                .Where(entry =>
                {
                    InventoryTarget? target = set.Inventory.FirstOrDefault(value => value.DefName == entry.DefName);
                    if (target == null)
                    {
                        return false;
                    }
                    return string.IsNullOrEmpty(term)
                        || entry.DefName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || DefLabel(entry.DefName).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                })
                .ToList();
            if (entries.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoInventory", "No inventory items."));
                return;
            }

            if (Event.current.type == EventType.MouseUp
                && inventoryLocalDrag.Complete(out int sourceIndex, out int targetIndex,
                    out bool targetBefore))
            {
                ApplyInventoryLocalDrop(entries, sourceIndex, targetIndex, targetBefore);
            }
            UiScrollPane.Draw(list, ref inventoryLocalScroll, Mathf.Max(list.height, entries.Count * 34f + 4f),
                inventoryLocalScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, 30f, 4f);
                    for (int i = 0; i < entries.Count; i++)
                    {
                        EquipmentEntry entry = entries[i];
                        InventoryTarget? target = set.Inventory.FirstOrDefault(value => value.DefName == entry.DefName);
                        if (target == null)
                        {
                            continue;
                        }
                        Rect row = rows.Next();
                        bool hovered = Mouse.IsOver(row);
                        bool isTarget = inventoryLocalDrag.IsTarget(i);
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && Mouse.IsOver(row))
                        {
                            RemoveInventoryTarget(entry.DefName);
                            Event.current.Use();
                            break;
                        }
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && Mouse.IsOver(row) && !inventoryLocalDrag.IsAny)
                        {
                            inventoryLocalDrag.Begin(i, Event.current.mousePosition);
                        }
                        else if (inventoryLocalDrag.IsAny && Mouse.IsOver(row))
                        {
                            inventoryLocalDrag.Hover(i,
                                Mouse.IsOver(new Rect(row.x, row.y, row.width, row.height / 2f)),
                                Event.current.mousePosition);
                        }

                        DrawLocalRow(row, entry.DefName, DefLabel(entry.DefName),
                            hovered && !inventoryLocalDrag.Active
                            ? BuildInventoryTooltip(entry.DefName) : null,
                            hovered || isTarget, false, false, false);
                        if (isTarget)
                        {
                            UiDragGhost.DrawInsertion(row, inventoryLocalDrag.TargetBefore);
                        }
                        Text.Font = GameFont.Tiny;
                        Text.Anchor = TextAnchor.UpperRight;
                        Color old = GUI.color;
                        GUI.color = UiColors.WarningText;
                        Widgets.Label(new Rect(row.xMax - 78f, row.y + 4f, 34f, 14f),
                            target.Expected.ToString());
                        GUI.color = old;
                        Text.Anchor = TextAnchor.UpperLeft;
                        Text.Font = GameFont.Small;
                        Rect minus = new Rect(row.xMax - 42f, row.y + 5f, 18f, 18f);
                        Rect plus = new Rect(row.xMax - 21f, row.y + 5f, 18f, 18f);
                        int step = UiQuantityStep.Current();
                        TooltipHandler.TipRegion(minus, T("OrderedWork.Equipment.QuantityStepTip",
                            "Shift x10 · Ctrl x100 · Ctrl+Shift x1000."));
                        TooltipHandler.TipRegion(plus, T("OrderedWork.Equipment.QuantityStepTip",
                            "Shift x10 · Ctrl x100 · Ctrl+Shift x1000."));
                        if (Widgets.ButtonText(minus, "−"))
                        {
                            ChangeInventory(entry.DefName, -step);
                            break;
                        }
                        if (Widgets.ButtonText(plus, "+"))
                        {
                            ChangeInventory(entry.DefName, step);
                            break;
                        }
                        bool dragPending = inventoryLocalDrag.Active;
                        if (!dragPending && Widgets.ButtonInvisible(row))
                        {
                            metadataState.SelectedDefName = entry.DefName;
                        }
                    }
                }, true, Mathf.Max(list.width, 220f), false, inventoryLocalDrag.IsAny);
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

            UiScrollPane.Draw(list, ref availableScroll, Mathf.Max(list.height, candidates.Count * (UiCard.RowHeight(false) + 4f) + 4f), availableScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, UiCard.RowHeight(false), 4f);
                    foreach (ThingDef def in candidates)
                    {
                        Rect row = rows.Next();
                        BlockWindowDragOver(row);
                        bool hovered = Mouse.IsOver(row);
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && Mouse.IsOver(row))
                        {
                            AssignInventory(def.defName);
                            Event.current.Use();
                            break;
                        }
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && Event.current.clickCount >= 2 && Mouse.IsOver(row))
                        {
                            AssignInventory(def.defName);
                            Event.current.Use();
                            break;
                        }
                        if (DrawCandidateCard(row, def.defName, def.LabelCap.ToString(),
                            hovered ? BuildInventoryTooltip(def.defName) : null, hovered))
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
            string tooltip = def.LabelCap + "\n\n" + def.description;
            InventoryTarget? target = set?.Inventory.FirstOrDefault(value =>
                string.Equals(value.DefName, defName, StringComparison.Ordinal));
            if (target != null)
            {
                tooltip += "\n" + T("OrderedWork.Equipment.Quantity", "Quantity")
                    + ": " + target.Expected;
            }
            return tooltip + "\n\n" + T("OrderedWork.Equipment.Editor.InventoryTooltip",
                "Left-click select; double-click or right-click add.");
        }
    }
}
