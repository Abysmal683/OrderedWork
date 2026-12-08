using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OrderedWork.Config;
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
        private void DrawAddedGlobal(Rect list)
        {
            if (set == null || set.ExecutionOrder.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives added."));
                return;
            }

            string term = (addedSearch ?? "").Trim();
            List<EquipmentEntry> entries = set.ExecutionOrder
                .Where(entry => entry != null && IsVisibleGlobalEntry(entry, term))
                .ToList();
            if (entries.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives added."));
                return;
            }

            if (Event.current.type == EventType.MouseUp
                && addedGlobalDrag.TryComplete(out UiDragResult globalDrop))
            {
                ApplyAddedGlobalDrop(entries, globalDrop);
            }
            float rowHeight = UiCard.RowHeight(true);
            UiScrollPane.Draw(list, ref addedScroll,
                Mathf.Max(list.height, entries.Count * (rowHeight + 4f) + 4f), addedScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, rowHeight, 4f);
                    for (int i = 0; i < entries.Count; i++)
                    {
                        EquipmentEntry entry = entries[i];
                        int order = set.ExecutionOrder.IndexOf(entry) + 1;
                        bool selected = entry.Kind == EquipmentEntryKind.ApparelCell
                            ? selectedCells.Contains(entry.Cell)
                            : selectedGlobalRowKey == entry.Key;
                        Rect row = rows.Next();
                        BlockWindowDragOver(row);
                        bool hovered = GroupContains(row);
                        if (hovered)
                        {
                            string? hoverDef = entry.Kind == EquipmentEntryKind.ApparelCell
                                ? set.Cells.FirstOrDefault(value => value.Cell == entry.Cell)?.Alternatives
                                    .OrderBy(value => value.Priority).FirstOrDefault()?.DefName
                                : entry.Kind == EquipmentEntryKind.Weapon
                                    ? set.PrimaryEquipmentAlternatives?.FirstOrDefault()
                                    : entry.DefName;
                            metadataState.HoverDefName = hoverDef;
                            if (entry.Kind == EquipmentEntryKind.ApparelCell
                                && !string.IsNullOrWhiteSpace(hoverDef)
                                && catalog.Footprints.TryGetValue(hoverDef!, out ApparelFootprint? hoverFootprint))
                            {
                                previewDefName = hoverDef;
                                previewCells = new HashSet<ApparelSlotKey>(hoverFootprint.AllCells);
                            }
                        }
                        bool source = addedGlobalDrag.IsSource(i);
                        bool target = addedGlobalDrag.IsTarget(i);
                        Color? outline = source || selected || target ? UiColors.SelectionGreen
                            : (hovered ? UiColors.AvailableHighlight : null);
                        Color? fill = selected ? UiColors.PinnedGreen : (hovered ? UiColors.CellHover : null);

                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && Mouse.IsOver(row))
                        {
                            if (entry.Kind == EquipmentEntryKind.ApparelCell)
                            {
                                CellRule? removeRule = set.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                                if (removeRule != null)
                                {
                                    ConfirmRemoveCell(removeRule);
                                }
                            }
                            else if (entry.Kind == EquipmentEntryKind.Weapon)
                            {
                                ConfirmRemoveWeapon();
                            }
                            else
                            {
                                ConfirmRemoveInventory(entry.DefName);
                            }
                            Event.current.Use();
                            break;
                        }

                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && Mouse.IsOver(row) && !addedGlobalDrag.IsAny)
                        {
                            addedGlobalDrag.Begin(i, entry.Key, Event.current.mousePosition);
                        }
                        else if (addedGlobalDrag.IsAny && Mouse.IsOver(row))
                        {
                            addedGlobalDrag.Hover(new UiDragTarget(i, entry.Key,
                                    Mouse.IsOver(new Rect(row.x, row.y, row.width, row.height / 2f))),
                                Event.current.mousePosition);
                        }

                        string label = EntryLabel(entry);
                        string sub = EntrySubLabel(entry, order);
                        bool cardClicked = UiCard.Draw(row, label, sub, selected,
                            EntryIcon(entry),
                            hovered && !addedGlobalDrag.Active ? EntryTooltip(entry) : null,
                            outline, fill);
                        if (cardClicked && !addedGlobalDrag.Active)
                        {
                            HandleGlobalClick(entry);
                        }
                        if (target)
                        {
                            UiDragGhost.DrawInsertion(row, UiDragAxis.Horizontal,
                                addedGlobalDrag.TargetBefore);
                        }
                        if (entry.Kind == EquipmentEntryKind.ApparelCell)
                        {
                            DrawCellStateStrip(row, entry.Cell);
                            if (effectivePlan != null &&
                                effectivePlan.Cells.TryGetValue(entry.Cell, out EquipmentCellState? cellState) &&
                                cellState != null)
                            {
                                if (cellState.Kind == EquipmentCellStateKind.Alternative &&
                                    effectivePlan.ByCell.TryGetValue(entry.Cell, out EquipmentSelection? chosen) &&
                                    chosen != null)
                                {
                                    CellRule? ruleRow = set.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                                    CellAlternative? firstRow = ruleRow?.Alternatives
                                        .OrderBy(value => value.Priority).FirstOrDefault();
                                    if (firstRow != null &&
                                        !string.Equals(chosen.DefName, firstRow.DefName, StringComparison.Ordinal))
                                    {
                                        DrawSubstituteBadge(row, chosen.DefName, target ? 24f : 4f);
                                    }
                                }
                                else if (cellState.Kind == EquipmentCellStateKind.Interference)
                                {
                                    DrawReservedBadge(row, cellState.DefName, target ? 24f : 4f);
                                }
                            }
                        }

                        if (target)
                        {
                            Color old = GUI.color;
                            GUI.color = UiColors.DisabledText;
                            Widgets.Label(new Rect(row.xMax - 18f, row.y + 4f, 14f, 20f), "≡");
                            GUI.color = old;
                        }
                    }
                }, true, Mathf.Max(list.width, 240f), false, addedGlobalDrag.IsAny);
            if (addedGlobalDrag.Active && addedGlobalDrag.SourceIndex >= 0
                && addedGlobalDrag.SourceIndex < entries.Count)
            {
                EquipmentEntry sourceEntry = entries[addedGlobalDrag.SourceIndex];
                UiDragGhost.DrawFloating(EntryIcon(sourceEntry), EntryLabel(sourceEntry),
                    Event.current.mousePosition);
            }
        }
        private bool IsVisibleGlobalEntry(EquipmentEntry entry, string term)
        {
            string text;
            if (entry.Kind == EquipmentEntryKind.ApparelCell)
            {
                CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                if (rule == null || rule.Alternatives.Count == 0)
                {
                    return false;
                }
                StringBuilder search = new StringBuilder();
                search.Append(RowLabel(entry.Cell.BodyPartGroupDefName)).Append(" · ")
                    .Append(LayerLabel(entry.Cell.ApparelLayerDefName));
                if (effectivePlan != null &&
                    effectivePlan.ByCell.TryGetValue(entry.Cell, out EquipmentSelection? selected) &&
                    selected != null &&
                    !string.IsNullOrWhiteSpace(selected.DefName))
                {
                    search.Append(' ').Append(selected.DefName).Append(' ').Append(DefLabel(selected.DefName));
                }
                foreach (CellAlternative alternative in rule.Alternatives)
                {
                    search.Append(' ').Append(alternative.DefName).Append(' ').Append(DefLabel(alternative.DefName));
                }
                text = search.ToString();
            }
            else if (entry.Kind == EquipmentEntryKind.Weapon)
            {
                text = "weapon tool " + string.Join(" ", (set?.PrimaryEquipmentAlternatives ?? new List<string>())
                    .Select(DefLabel));
                if ((set?.PrimaryEquipmentAlternatives?.Count ?? 0) == 0)
                {
                    return false;
                }
            }
            else
            {
                InventoryTarget? target = set?.Inventory.FirstOrDefault(value => value.DefName == entry.DefName);
                if (target == null)
                {
                    return false;
                }
                text = entry.DefName + " " + DefLabel(entry.DefName);
            }
            return string.IsNullOrEmpty(term) || text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        private string EntryLabel(EquipmentEntry entry)
        {
            if (entry.Kind == EquipmentEntryKind.ApparelCell)
            {
                CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                CellAlternative? primary = rule?.Alternatives.OrderBy(value => value.Priority).FirstOrDefault();
                return primary == null ? RowLabel(entry.Cell.BodyPartGroupDefName) : DefLabel(primary.DefName);
            }
            if (entry.Kind == EquipmentEntryKind.Weapon)
            {
                string? weapon = set?.PrimaryEquipmentAlternatives?.FirstOrDefault();
                return weapon == null ? T("OrderedWork.Equipment.Editor.WeaponEmpty", "No primary weapon or tool") : DefLabel(weapon);
            }
            return DefLabel(entry.DefName);
        }
        private string EntrySubLabel(EquipmentEntry entry, int order)
        {
            if (entry.Kind == EquipmentEntryKind.ApparelCell)
            {
                CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                return "#" + order + " · " + (rule?.Alternatives.Count ?? 0) + " · "
                    + RowLabel(entry.Cell.BodyPartGroupDefName) + " · " + LayerLabel(entry.Cell.ApparelLayerDefName);
            }
            if (entry.Kind == EquipmentEntryKind.Weapon)
            {
                return "#" + order + " · " + (set?.PrimaryEquipmentAlternatives?.Count ?? 0)
                    + " · " + T("OrderedWork.Equipment.Editor.WeaponTitle", "Weapon / Tool");
            }
            InventoryTarget? target = set?.Inventory.FirstOrDefault(value => value.DefName == entry.DefName);
            return "#" + order + " · " + (target?.Expected ?? 0) + " · "
                + T("OrderedWork.Equipment.Editor.InventoryLabel", "Inventory");
        }
        private Texture2D? EntryIcon(EquipmentEntry entry)
        {
            if (entry.Kind == EquipmentEntryKind.ApparelCell)
            {
                CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                string? defName = rule?.Alternatives.OrderBy(value => value.Priority).FirstOrDefault()?.DefName;
                return ApparelIconResolver.IconOf(defName);
            }
            if (entry.Kind == EquipmentEntryKind.Weapon)
            {
                return ApparelIconResolver.IconOf(set?.PrimaryEquipmentAlternatives?.FirstOrDefault());
            }
            return ApparelIconResolver.IconOf(entry.DefName);
        }
        private string? EntryTooltip(EquipmentEntry entry)
        {
            if (entry.Kind == EquipmentEntryKind.ApparelCell)
            {
                CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                CellAlternative? primary = rule?.Alternatives.OrderBy(value => value.Priority).FirstOrDefault();
                string? defName = primary?.DefName;
                if (defName == null)
                {
                    return T("OrderedWork.Equipment.Editor.CellEmpty", "No apparel in this cell.");
                }
                string tooltip = BuildApparelTooltip(defName, RowLabel(entry.Cell.BodyPartGroupDefName) + " · "
                    + LayerLabel(entry.Cell.ApparelLayerDefName), rule?.Alternatives.Count ?? 0,
                    set?.ExecutionOrder.IndexOf(entry) + 1 ?? 0, true);
                if (effectivePlan != null &&
                    effectivePlan.ByCell.TryGetValue(entry.Cell, out EquipmentSelection? selected) &&
                    selected != null &&
                    !string.IsNullOrWhiteSpace(selected.DefName) &&
                    !string.Equals(selected.DefName, defName, StringComparison.Ordinal))
                {
                    tooltip += "\n" + T("OrderedWork.Equipment.Editor.Substitute", "Substitute") + ": "
                        + DefLabel(selected.DefName);
                }
                if (effectivePlan != null &&
                    effectivePlan.Cells.TryGetValue(entry.Cell, out EquipmentCellState? cellState) &&
                    cellState != null &&
                    cellState.Kind == EquipmentCellStateKind.Interference &&
                    !string.IsNullOrWhiteSpace(cellState.DefName))
                {
                    tooltip += "\n" + T("OrderedWork.Equipment.Editor.ReservedBy", "Reserved by") + ": "
                        + DefLabel(cellState.DefName);
                }
                return tooltip;
            }
            if (entry.Kind == EquipmentEntryKind.Weapon)
            {
                string? weapon = set?.PrimaryEquipmentAlternatives?.FirstOrDefault();
                return weapon == null ? null : BuildWeaponTooltip(weapon);
            }
            return BuildApparelTooltip(entry.DefName, null, 0, 0, true);
        }
        private void HandleGlobalClick(EquipmentEntry entry)
        {
            float now = Time.realtimeSinceStartup;
            bool doubleClick = string.Equals(lastGlobalClickKey, entry.Key,
                    StringComparison.Ordinal)
                && now - lastGlobalClickAt <= 0.35f;
            lastGlobalClickKey = entry.Key;
            lastGlobalClickAt = now;
            selectedGlobalRowKey = entry.Key;
            metadataState.SelectedDefName = entry.Kind == EquipmentEntryKind.ApparelCell
                ? set?.Cells.FirstOrDefault(value => value.Cell == entry.Cell)?.Alternatives
                    .OrderBy(value => value.Priority).FirstOrDefault()?.DefName
                : entry.Kind == EquipmentEntryKind.Weapon
                    ? set?.PrimaryEquipmentAlternatives?.FirstOrDefault()
                    : entry.DefName;
            if (doubleClick)
            {
                SelectGlobalEntry(entry);
            }
        }
        private void SelectGlobalEntry(EquipmentEntry entry)
        {
            selectedGlobalRowKey = null;
            EnterGlobalEntryContext(entry);
        }
        private void ConfirmRemoveWeapon()
        {
            if (set == null)
            {
                return;
            }
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                T("OrderedWork.Equipment.Editor.RemoveWeaponConfirm", "Remove all weapon/tool alternatives from this set?"),
                delegate
                {
                    set.PrimaryEquipmentAlternatives?.Clear();
                    set.ExecutionOrder?.RemoveAll(entry => entry.Kind == EquipmentEntryKind.Weapon);
                    ClearWeaponContextAfterRemoval();
                    dirty = true;
                },
                true,
                T("OrderedWork.Equipment.Editor.RemoveWeaponTitle", "Remove weapon slot")));
        }
        private void ConfirmRemoveInventory(string defName)
        {
            if (set == null)
            {
                return;
            }
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                T("OrderedWork.Equipment.Editor.RemoveInventoryConfirm", "Remove this inventory item from the set?") + "\n" + DefLabel(defName),
                delegate
                {
                    set.Inventory.RemoveAll(target => target.DefName == defName);
                    set.ExecutionOrder?.RemoveAll(entry =>
                        entry.Kind == EquipmentEntryKind.InventoryItem && entry.DefName == defName);
                    if (string.Equals(metadataState.SelectedDefName, defName, StringComparison.Ordinal))
                    {
                        metadataState.SelectedDefName = null;
                    }
                    dirty = true;
                },
                true,
                T("OrderedWork.Equipment.Editor.RemoveInventoryTitle", "Remove inventory item")));
        }
        private void ApplyAddedGlobalDrop(List<EquipmentEntry> entries,
            UiDragResult result)
        {
            int sourceIndex = result.SourceIndex;
            int targetIndex = result.TargetIndex;
            if (set == null || sourceIndex < 0 || targetIndex < 0
                || sourceIndex >= entries.Count || targetIndex >= entries.Count)
            {
                return;
            }
            EquipmentEntry? sourceEntry = entries.FirstOrDefault(value =>
                value.Key == result.SourceKey) ?? entries[sourceIndex];
            EquipmentEntry? targetEntry = entries.FirstOrDefault(value =>
                value.Key == result.TargetKey) ?? entries[targetIndex];
            int sourceExec = set.ExecutionOrder.IndexOf(sourceEntry);
            int targetExec = set.ExecutionOrder.IndexOf(targetEntry);
            if (sourceExec < 0 || targetExec < 0)
            {
                return;
            }
            if (!result.Before)
            {
                targetExec++;
            }
            if (sourceExec < targetExec)
            {
                targetExec--;
            }
            bool moved = EquipmentSetEditing.MoveExecutionGroup(set, sourceEntry.Key, targetExec);
            if (!moved)
            {
                moved = EquipmentSetEditing.MoveExecutionEntry(set, sourceEntry.Key, targetExec);
            }
            if (moved)
            {
                dirty = true;
            }
            OrderedWorkMod.DebugLog("[OrderedWork][RowDrag] global apply moved=" + moved
                + " source=" + sourceEntry.Key + " target=" + targetEntry.Key, OrderedWorkLogCategory.Equipment);
        }
    }
}