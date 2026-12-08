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
    {        private void DrawAdded(Rect area)
        {
            Widgets.Label(new Rect(area.x, area.y, Mathf.Max(0f, area.width - 164f), 20f),
                T("OrderedWork.Equipment.Editor.Added", "Added"));
            Rect toggle = new Rect(area.xMax - 78f, area.y, 78f, 20f);
            if (UiButtonBar.Button(toggle, addedGlobal
                    ? T("OrderedWork.Equipment.Editor.Global", "Global")
                    : T("OrderedWork.Equipment.Editor.Local", "Local")))
            {
                ClearInventoryDragState();
                context.SetAddedGlobal(!context.AddedGlobal);
            }
            if (addedGlobal && set != null)
            {
                Rect groupButton = new Rect(area.xMax - 156f, area.y, 74f, 20f);
                bool grouped = EquipmentSetEditing.IsGroupedByPrimary(set);
                if (UiButtonBar.Button(groupButton, T("OrderedWork.Equipment.Editor.Group", "Group"), !grouped,
                    grouped ? T("OrderedWork.Equipment.Editor.GroupDone", "Already grouped by primary apparel.") : null))
                {
                    if (EquipmentSetEditing.GroupByPrimary(set))
                    {
                        dirty = true;
                        addedSearch = "";
                    }
                }
            }

            Rect searchRect = new Rect(area.x, area.y + 22f, area.width, 24f);
            addedSearch = UiSearchField.Draw(searchRect, addedSearch,
                T("OrderedWork.Equipment.Editor.SearchAdded", "Search added apparel."));
            Rect list = new Rect(area.x, area.y + 50f, area.width, Mathf.Max(0f, area.height - 50f));
            if (addedGlobal)
            {
                DrawAddedGlobal(list);
            }
            else
            {
                DrawAddedLocal(list);
            }
        }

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

        private readonly UiDragState addedGlobalDrag = new UiDragState("global");
        private readonly UiDragState addedLocalCellDrag = new UiDragState("cell");
        private readonly UiDragState addedLocalWeaponDrag = new UiDragState("weapon");
        private readonly UiDragState addedLocalGroupDrag = new UiDragState("group");
        private readonly UiDragState addedLocalGroupHeaderDrag = new UiDragState("group-header");
        private ApparelSlotKey? addedLocalGroupCell;
        private string? selectedGlobalRowKey;
        private float lastGlobalClickAt;
        private string? lastGlobalClickKey;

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
        private void ConfirmRemoveCell(CellRule rule)
        {
            if (set == null || rule == null)
            {
                return;
            }

            string cellName = RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
            string items = string.Join(", ", rule.Alternatives
                .OrderBy(value => value.Priority)
                .Select(value => DefLabel(value.DefName)));
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                T("OrderedWork.Equipment.Editor.RemoveItemConfirm",
                    "Remove this cell and the matching apparel from other cells?") + "\n"
                    + cellName + "\n" + items,
                delegate
                {
                    int removed = EquipmentSetEditing.RemoveTargetAndSharedItems(set, rule.Cell);
                    selectedCells.RemoveWhere(cell => !set.Cells.Any(value => value.Cell == cell));
                    SyncCellContextAfterRemoval();
                    dirty = true;
                    if (removed > 0)
                    {
                        OrderedWorkMod.DebugLog("Removed " + removed + " equipment cell(s) for target "
                            + cellName + ".", OrderedWorkLogCategory.Equipment);
                    }
                },
                true,
                T("OrderedWork.Equipment.Editor.RemoveItemTitle", "Remove sharing cells")));
        }

        private void DrawAddedLocalWeapon(Rect list)
        {
            if (set == null)
            {
                return;
            }

            string term = (addedSearch ?? "").Trim();
            List<string> alternatives = (set.PrimaryEquipmentAlternatives ?? new List<string>())
                .Where(value => string.IsNullOrEmpty(term)
                    || value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || DefLabel(value).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
            if (alternatives.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.WeaponNoAlternatives", "No weapon alternatives."));
                return;
            }

            if (Event.current.type == EventType.MouseUp
                && addedLocalWeaponDrag.TryComplete(out UiDragResult weaponDrop))
            {
                ApplyAddedLocalWeaponDrop(alternatives, weaponDrop);
            }
            UiScrollPane.Draw(list, ref addedScroll,
                Mathf.Max(list.height, alternatives.Count * (UiCard.RowHeight(false) + 4f) + 4f),
                addedScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, UiCard.RowHeight(false), 4f);
                    for (int i = 0; i < alternatives.Count; i++)
                    {
                        string defName = alternatives[i];
                        Rect row = rows.Next();
                        BlockWindowDragOver(row);
                        bool hovered = GroupContains(row);
                        if ((Event.current.type == EventType.MouseDown && Event.current.button == 1
                                || Event.current.type == EventType.MouseDown && Event.current.button == 0
                                && Event.current.clickCount >= 2)
                            && Mouse.IsOver(row))
                        {
                            if (set.PrimaryEquipmentAlternatives != null)
                            {
                                set.PrimaryEquipmentAlternatives.RemoveAll(value =>
                                    string.Equals(value, defName, StringComparison.Ordinal));
                            }
                            dirty = true;
                            metadataState.SelectedDefName = null;
                            Event.current.Use();
                            break;
                        }

                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && Mouse.IsOver(row) && !addedLocalWeaponDrag.IsAny)
                        {
                            addedLocalWeaponDrag.Begin(i, defName, Event.current.mousePosition);
                            metadataState.SelectedDefName = defName;
                        }
                        else if (addedLocalWeaponDrag.IsAny && Mouse.IsOver(row))
                        {
                            addedLocalWeaponDrag.Hover(new UiDragTarget(i, defName,
                                    Mouse.IsOver(new Rect(row.x, row.y, row.width, row.height / 2f))),
                                Event.current.mousePosition);
                        }
                        bool target = addedLocalWeaponDrag.IsTarget(i);
                        bool dragging = target;
                        if (DrawLocalRow(row, defName, DefLabel(defName),
                            hovered && !addedLocalWeaponDrag.Active ? BuildWeaponTooltip(defName) : null,
                            hovered || target, dragging, true) && !addedLocalWeaponDrag.Active)
                        {
                            metadataState.SelectedDefName = defName;
                        }
                        if (target)
                        {
                            UiDragGhost.DrawInsertion(row, UiDragAxis.Horizontal,
                                addedLocalWeaponDrag.TargetBefore);
                        }
                    }
                }, true, Mathf.Max(list.width, 240f), false, addedLocalWeaponDrag.IsAny);
            if (addedLocalWeaponDrag.Active && addedLocalWeaponDrag.SourceIndex >= 0
                && addedLocalWeaponDrag.SourceIndex < alternatives.Count)
            {
                string sourceDef = alternatives[addedLocalWeaponDrag.SourceIndex];
                UiDragGhost.DrawFloating(ApparelIconResolver.IconOf(sourceDef),
                    DefLabel(sourceDef), Event.current.mousePosition);
            }
        }

        private void DrawAddedLocal(Rect list)
        {
            if (inventoryPicker)
            {
                DrawAddedLocalInventory(list);
                return;
            }
            if (weaponPicker)
            {
                DrawAddedLocalWeapon(list);
                return;
            }
            if (selectedCells.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.SelectCell", "Select a cell."));
                return;
            }

            List<CellRule> rules = SelectedRules();
            if (rules.Count > 1)
            {
                DrawAddedLocalGrouped(list, rules);
                return;
            }
            string term = (addedSearch ?? "").Trim();
            List<CellAlternative> alternatives = rules
                .SelectMany(rule => rule.Alternatives)
                .GroupBy(value => value.DefName, StringComparer.Ordinal)
                .Select(group => group.OrderBy(value => value.Priority).First())
                .Where(value => string.IsNullOrEmpty(term)
                    || value.DefName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || DefLabel(value.DefName).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(value => value.Priority)
                .ThenBy(value => value.DefName, StringComparer.Ordinal)
                .ToList();
            if (alternatives.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives for this cell."));
                return;
            }

            if (Event.current.type == EventType.MouseUp
                && addedLocalCellDrag.TryComplete(out UiDragResult cellDrop))
            {
                ApplyAddedLocalCellDrop(alternatives, cellDrop);
            }
            UiScrollPane.Draw(list, ref addedScroll, Mathf.Max(list.height, alternatives.Count * (UiCard.RowHeight(false) + 4f) + 4f), addedScrollOwner, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, UiCard.RowHeight(false), 4f);
                for (int i = 0; i < alternatives.Count; i++)
                {
                    CellAlternative alternative = alternatives[i];
                    Rect row = rows.Next();
                        BlockWindowDragOver(row);
                    string sub = DefLabel(alternative.DefName);
                    if (Mouse.IsOver(row))
                    {
                        previewDefName = alternative.DefName;
                        metadataState.HoverDefName = alternative.DefName;
                        if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? footprint))
                        {
                            previewCells = new HashSet<ApparelSlotKey>(footprint.AllCells);
                        }
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && Mouse.IsOver(row))
                    {
                        if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? footprint))
                        {
                            EquipmentSetEditing.RemoveByFootprint(set, alternative.DefName, footprint);
                        }
                        else
                        {
                            foreach (CellRule rule in rules)
                            {
                                rule.Alternatives.RemoveAll(value =>
                                    string.Equals(value.DefName, alternative.DefName, StringComparison.Ordinal));
                                EquipmentSetEditing.NormalizePriorities(rule);
                            }
                        }
                        dirty = true;
                        Event.current.Use();
                        break;
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                        && Event.current.clickCount >= 2 && Mouse.IsOver(row))
                    {
                        if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? doubleFootprint))
                        {
                            EquipmentSetEditing.RemoveByFootprint(set, alternative.DefName, doubleFootprint);
                            dirty = true;
                            Event.current.Use();
                            break;
                        }
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                        && Mouse.IsOver(row) && !addedLocalCellDrag.IsAny)
                    {
                        addedLocalCellDrag.Begin(i, alternative.DefName, Event.current.mousePosition);
                        metadataState.SelectedDefName = alternative.DefName;
                    }
                    else if (addedLocalCellDrag.IsAny && Mouse.IsOver(row))
                    {
                        addedLocalCellDrag.Hover(new UiDragTarget(i, alternative.DefName,
                                Mouse.IsOver(new Rect(row.x, row.y, row.width, row.height / 2f))),
                            Event.current.mousePosition);
                    }

                    bool target = addedLocalCellDrag.IsTarget(i);
                    if (DrawLocalRow(row, alternative.DefName, sub,
                        Mouse.IsOver(row) && !addedLocalCellDrag.Active
                        ? BuildApparelTooltip(alternative.DefName, null, alternatives.Count, 0, true) : null,
                        Mouse.IsOver(row) || target, target, true, true,
                        LocalAlternativeColor(rules[0], alternative.DefName),
                        LocalPrimaryDef(rules[0], alternative.DefName)) && !addedLocalCellDrag.Active)
                    {
                        metadataState.SelectedDefName = alternative.DefName;
                    }
                    if (target)
                    {
                        UiDragGhost.DrawInsertion(row, UiDragAxis.Horizontal,
                            addedLocalCellDrag.TargetBefore);
                    }
                }
            }, true, Mathf.Max(list.width, 240f), false, addedLocalCellDrag.IsAny);
            if (addedLocalCellDrag.Active && addedLocalCellDrag.SourceIndex >= 0
                && addedLocalCellDrag.SourceIndex < alternatives.Count)
            {
                string sourceDef = alternatives[addedLocalCellDrag.SourceIndex].DefName;
                UiDragGhost.DrawFloating(ApparelIconResolver.IconOf(sourceDef),
                    DefLabel(sourceDef), Event.current.mousePosition);
            }
        }

        private void ApplyAddedLocalGroupHeaderDrop(List<CellRule> visible,
            UiDragResult result)
        {
            int sourceIndex = result.SourceIndex;
            int targetIndex = result.TargetIndex;
            if (set == null || sourceIndex < 0 || targetIndex < 0
                || sourceIndex >= visible.Count || targetIndex >= visible.Count)
            {
                return;
            }
            EquipmentEntry? sourceEntry = set.ExecutionOrder.FirstOrDefault(value =>
                value != null && value.Key == result.SourceKey);
            EquipmentEntry? targetEntry = set.ExecutionOrder.FirstOrDefault(value =>
                value != null && value.Key == result.TargetKey);
            if (sourceEntry == null || targetEntry == null)
            {
                return;
            }
            int sourceExec = set.ExecutionOrder.IndexOf(sourceEntry);
            int targetExec = set.ExecutionOrder.IndexOf(targetEntry);
            if (sourceExec < 0 || targetExec < 0)
            {
                return;
            }
            if (!result.Before) targetExec++;
            if (sourceExec < targetExec) targetExec--;
            if (EquipmentSetEditing.MoveExecutionEntry(set, sourceEntry.Key, targetExec))
            {
                dirty = true;
            }
        }

        private void ApplyAddedLocalGroupDrop(List<CellRule> visible,
            List<List<CellAlternative>> items, ApparelSlotKey cell,
            UiDragResult result)
        {
            int sourceIndex = result.SourceIndex;
            int targetIndex = result.TargetIndex;
            if (sourceIndex < 0 || targetIndex < 0)
            {
                return;
            }
            CellRule? rule = visible.FirstOrDefault(value => value.Cell == cell);
            if (rule == null || string.IsNullOrEmpty(result.SourceKey)
                || string.IsNullOrEmpty(result.TargetKey))
            {
                return;
            }
            int separator = result.SourceKey.IndexOf("::", StringComparison.Ordinal);
            string sourceDef = separator >= 0 ? result.SourceKey.Substring(separator + 2) : result.SourceKey;
            int targetSeparator = result.TargetKey.IndexOf("::", StringComparison.Ordinal);
            string targetDef = targetSeparator >= 0 ? result.TargetKey.Substring(targetSeparator + 2) : result.TargetKey;
            int targetAlt = rule.Alternatives
                .OrderBy(value => value.Priority)
                .ToList()
                .FindIndex(value => string.Equals(value.DefName, targetDef,
                    StringComparison.Ordinal));
            if (targetAlt < 0)
            {
                return;
            }
            int sourceAlt = rule.Alternatives
                .OrderBy(value => value.Priority)
                .ToList()
                .FindIndex(value => string.Equals(value.DefName, sourceDef,
                    StringComparison.Ordinal));
            int index = targetAlt + (result.Before ? 0 : 1);
            if (sourceAlt >= 0 && sourceAlt < index)
            {
                index--;
            }
            bool moved = EquipmentSetEditing.MoveAlternative(rule, sourceDef, index);
            if (moved) dirty = true;
            OrderedWorkMod.DebugLog("[OrderedWork][RowDrag:group] apply moved=" + moved
                + " index=" + index + " source=" + sourceDef + " target=" + targetDef, OrderedWorkLogCategory.Equipment);
        }

        private void ApplyAddedLocalWeaponDrop(List<string> alternatives,
            UiDragResult result)
        {
            int sourceIndex = result.SourceIndex;
            int targetIndex = result.TargetIndex;
            if (sourceIndex < 0 || targetIndex < 0
                || sourceIndex >= alternatives.Count || targetIndex >= alternatives.Count)
            {
                return;
            }
            sourceIndex = alternatives.FindIndex(value =>
                string.Equals(value, result.SourceKey, StringComparison.Ordinal));
            targetIndex = alternatives.FindIndex(value =>
                string.Equals(value, result.TargetKey, StringComparison.Ordinal));
            if (sourceIndex < 0 || targetIndex < 0)
            {
                return;
            }
            int index = targetIndex + (result.Before ? 0 : 1);
            if (sourceIndex < index) index--;
            bool moved = EquipmentSetEditing.MovePrimaryAlternative(set,
                alternatives[sourceIndex], index);
            if (moved) dirty = true;
            OrderedWorkMod.DebugLog("[OrderedWork][RowDrag:weapon] apply moved=" + moved, OrderedWorkLogCategory.Equipment);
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

        private void ApplyAddedLocalCellDrop(List<CellAlternative> alternatives,
            UiDragResult result)
        {
            int sourceIndex = result.SourceIndex;
            int targetIndex = result.TargetIndex;
            if (sourceIndex < 0 || targetIndex < 0
                || sourceIndex >= alternatives.Count || targetIndex >= alternatives.Count)
            {
                return;
            }
            sourceIndex = alternatives.FindIndex(value =>
                string.Equals(value.DefName, result.SourceKey, StringComparison.Ordinal));
            targetIndex = alternatives.FindIndex(value =>
                string.Equals(value.DefName, result.TargetKey, StringComparison.Ordinal));
            if (sourceIndex < 0 || targetIndex < 0)
            {
                return;
            }
            int index = targetIndex + (result.Before ? 0 : 1);
            if (sourceIndex < index) index--;
            MoveAlternativeInSelection(alternatives[sourceIndex].DefName, index);
        }

        private static Vector2 GroupMouseLocal()
        {
            Vector3 point = GUI.matrix.inverse.MultiplyPoint3x4(
                new Vector3(Event.current.mousePosition.x, Event.current.mousePosition.y, 0f));
            return new Vector2(point.x, point.y);
        }

        private static bool GroupContains(Rect rect)
        {
            return rect.Contains(GroupMouseLocal());
        }

        private static bool GroupTargetBefore(Rect rect, UiDragState drag, int index)
        {
            float ratio = (GroupMouseLocal().y - rect.y) / Mathf.Max(1f, rect.height);
            if (drag.IsTarget(index))
            {
                if (ratio < 0.35f)
                {
                    return true;
                }
                if (ratio > 0.65f)
                {
                    return false;
                }
                return drag.TargetBefore;
            }
            return ratio < 0.5f;
        }

        private static string GroupedDragKey(ApparelSlotKey cell, string defName)
        {
            return cell.BodyDefName + "|" + cell.BodyPartGroupDefName + "|"
                + cell.ApparelLayerDefName + "::" + defName;
        }

        private void MoveAlternativeInSelection(string defName, int targetIndex)
        {
            bool changed = false;
            foreach (CellRule rule in SelectedRules())
            {
                changed |= EquipmentSetEditing.MoveAlternative(rule, defName, targetIndex);
            }
            if (changed)
            {
                dirty = true;
            }
        }

        private List<CellRule> SelectedRules()
        {
            if (set == null)
            {
                return new List<CellRule>();
            }
            return set.Cells.Where(rule => selectedCells.Contains(rule.Cell)).ToList();
        }

        private void DrawAddedLocalGrouped(Rect list, List<CellRule> rules)
        {
            if (set == null)
            {
                return;
            }
            bool useGap = OrderedWorkMod.Settings?.equipmentApparelDragGap ?? true;
            string term = (addedSearch ?? "").Trim();
            List<CellRule> visible = new List<CellRule>();
            List<List<CellAlternative>> items = new List<List<CellAlternative>>();
            float contentHeight = 4f;
            List<CellRule> orderedRules = rules
                .OrderBy(rule => ExecutionIndex(rule.Cell) < 0 ? int.MaxValue : ExecutionIndex(rule.Cell))
                .ThenBy(rule => rule.Cell.BodyPartGroupDefName, StringComparer.Ordinal)
                .ThenBy(rule => rule.Cell.ApparelLayerDefName, StringComparer.Ordinal)
                .ToList();
            foreach (CellRule rule in orderedRules)
            {
                string cellName = RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
                List<CellAlternative> alternatives = rule.Alternatives
                    .OrderBy(value => value.Priority)
                    .Where(value => string.IsNullOrEmpty(term)
                        || cellName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || value.DefName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || DefLabel(value.DefName).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
                if (alternatives.Count == 0)
                {
                    continue;
                }
                visible.Add(rule);
                items.Add(alternatives);
                contentHeight += 22f + alternatives.Count * (UiCard.RowHeight(false) + 4f);
            }

            if (visible.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives added."));
                return;
            }
            if (Event.current.type == EventType.MouseUp
                && addedLocalGroupHeaderDrag.TryComplete(out UiDragResult headerDrop))
            {
                ApplyAddedLocalGroupHeaderDrop(visible, headerDrop);
            }
            if (Event.current.type == EventType.MouseUp
                && addedLocalGroupCell != null
                && addedLocalGroupDrag.TryComplete(out UiDragResult groupDrop))
            {
                ApplyAddedLocalGroupDrop(visible, items, addedLocalGroupCell.Value, groupDrop);
                addedLocalGroupCell = null;
            }

            UiScrollPane.Draw(list, ref addedScroll, contentHeight, addedScrollOwner, delegate(Rect view)
            {
                float y = 2f;
                for (int r = 0; r < visible.Count; r++)
                {
                    CellRule rule = visible[r];
                    int order = ExecutionOrderNumber(rule.Cell);
                    string cellName = (order > 0 ? "#" + order + "  " : "")
                        + RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
                    Rect header = new Rect(0f, y, view.width, 20f);
                    BlockWindowDragOver(header);
                    Widgets.Label(header, cellName);
                    EquipmentEntry? entry = set.ExecutionOrder.FirstOrDefault(value =>
                        value != null && value.Kind == EquipmentEntryKind.ApparelCell && value.Cell == rule.Cell);
                    if (entry != null)
                    {
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && GroupContains(header) && !addedLocalGroupHeaderDrag.IsAny)
                        {
                            addedLocalGroupHeaderDrag.Begin(r, entry.Key, Event.current.mousePosition);
                        }
                        else if (addedLocalGroupHeaderDrag.IsAny && GroupContains(header)
                            && r != addedLocalGroupHeaderDrag.SourceIndex)
                        {
                            addedLocalGroupHeaderDrag.Hover(new UiDragTarget(r, entry.Key,
                                    GroupTargetBefore(header, addedLocalGroupHeaderDrag, r)),
                                Event.current.mousePosition);
                        }
                        if (addedLocalGroupHeaderDrag.IsTarget(r))
                        {
                            UiDragGhost.DrawInsertion(header, UiDragAxis.Horizontal,
                                addedLocalGroupHeaderDrag.TargetBefore);
                        }
                    }
                    if (Widgets.ButtonInvisible(header))
                    {
                        SelectTabForCell(rule.Cell);
                        metadataState.SelectedDefName = rule.Alternatives.FirstOrDefault()?.DefName;
                    }
                    y += 22f;
                    foreach (CellAlternative alternative in items[r])
                    {
                        int itemIndex = items[r].IndexOf(alternative);
                        Rect row = new Rect(0f, y, view.width, 30f);
                        bool hovered = GroupContains(row);
                        if (hovered)
                        {
                            metadataState.HoverDefName = alternative.DefName;
                            if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? hoverFootprint))
                            {
                                previewDefName = alternative.DefName;
                                previewCells = new HashSet<ApparelSlotKey>(hoverFootprint.AllCells);
                            }
                        }

                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                            && GroupContains(row) && !addedLocalGroupDrag.IsAny)
                        {
                            addedLocalGroupCell = rule.Cell;
                            addedLocalGroupDrag.Begin(itemIndex,
                                GroupedDragKey(rule.Cell, alternative.DefName),
                                Event.current.mousePosition);
                            metadataState.SelectedDefName = alternative.DefName;
                            SelectTabForCell(rule.Cell);
                        }
                        else if (addedLocalGroupDrag.IsAny
                            && addedLocalGroupCell == rule.Cell && GroupContains(row)
                            && itemIndex != addedLocalGroupDrag.SourceIndex)
                        {
                            addedLocalGroupDrag.Hover(new UiDragTarget(itemIndex,
                                    GroupedDragKey(rule.Cell, alternative.DefName),
                                    GroupTargetBefore(row, addedLocalGroupDrag, itemIndex)),
                                Event.current.mousePosition);
                        }

                        bool target = addedLocalGroupCell == rule.Cell
                            && addedLocalGroupDrag.IsTarget(itemIndex);
                        DrawLocalRow(row, alternative.DefName, DefLabel(alternative.DefName),
                            hovered && !addedLocalGroupDrag.Active
                            ? BuildApparelTooltip(alternative.DefName, null, 0, 0, true) : null,
                            hovered || target, target, false, false,
                            LocalAlternativeColor(rule, alternative.DefName),
                            LocalPrimaryDef(rule, alternative.DefName));
                        if (target)
                        {
                            UiDragGhost.DrawInsertion(row, UiDragAxis.Horizontal,
                                addedLocalGroupDrag.TargetBefore);
                        }
                        y += 32f;
                    }
                }
            }, true, Mathf.Max(list.width, 260f), false,
                addedLocalGroupDrag.IsAny || addedLocalGroupHeaderDrag.IsAny);
            if (addedLocalGroupHeaderDrag.Active
                && addedLocalGroupHeaderDrag.SourceIndex >= 0
                && addedLocalGroupHeaderDrag.SourceIndex < visible.Count)
            {
                CellRule headerRule = visible[addedLocalGroupHeaderDrag.SourceIndex];
                EquipmentEntry? headerEntry = set?.ExecutionOrder.FirstOrDefault(value =>
                    value != null && value.Kind == EquipmentEntryKind.ApparelCell
                    && value.Cell == headerRule.Cell);
                if (headerEntry != null)
                {
                    UiDragGhost.DrawFloating(EntryIcon(headerEntry),
                        EntryLabel(headerEntry), Event.current.mousePosition);
                }
            }
            else if (addedLocalGroupDrag.Active
                && addedLocalGroupDrag.SourceKey != null)
            {
                string sourceKey = addedLocalGroupDrag.SourceKey;
                int separator = sourceKey.IndexOf("::", StringComparison.Ordinal);
                string sourceDef = separator >= 0 ? sourceKey.Substring(separator + 2) : sourceKey;
                UiDragGhost.DrawFloating(ApparelIconResolver.IconOf(sourceDef),
                    DefLabel(sourceDef), Event.current.mousePosition);
            }
        }
    }
}
