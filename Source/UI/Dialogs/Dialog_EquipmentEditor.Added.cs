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
                addedGlobal = !addedGlobal;
            }
            if (addedGlobal && set != null)
            {
                Rect groupButton = new Rect(area.xMax - 156f, area.y, 74f, 20f);
                if (UiButtonBar.Button(groupButton, T("OrderedWork.Equipment.Editor.Group", "Group")))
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
            if (set == null || set.Cells.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives added."));
                return;
            }

            string term = (addedSearch ?? "").Trim();
            List<CellRule> rules = set.Cells
                .Where(rule => rule != null && rule.Alternatives.Count > 0)
                .Where(rule =>
                {
                    string cellName = RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
                    string primary = rule.Alternatives.OrderBy(value => value.Priority).First().DefName;
                    return string.IsNullOrEmpty(term)
                        || cellName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || primary.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || DefLabel(primary).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                })
                .ToList();
            if (rules.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives added."));
                return;
            }

            float globalRowHeight = UiCard.RowHeight(true);
            UiScrollPane.Draw(list, ref addedScroll, Mathf.Max(list.height, rules.Count * (globalRowHeight + 4f) + 4f), addedScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, globalRowHeight, 4f);
                    for (int i = 0; i < rules.Count; i++)
                    {
                        CellRule rule = rules[i];
                        CellAlternative primary = rule.Alternatives.OrderBy(value => value.Priority).First();
                        int order = set.Cells.IndexOf(rule) + 1;
                        string cellName = RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
                        string sub = "#" + order + " · " + rule.Alternatives.Count + " · " + cellName;
                        Rect row = rows.Next();
                        bool selected = selectedCells.Contains(rule.Cell);
                        bool hovered = Mouse.IsOver(row);
                        bool target = dragCellKey.HasValue && dragCellTargetIndex == set.Cells.IndexOf(rule)
                            && dragCellKey.Value != rule.Cell;
                        Color? outline = target || selected ? UiColors.SelectionGreen
                            : (hovered ? UiColors.AvailableHighlight : null);
                        if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                            && row.Contains(Event.current.mousePosition))
                        {
                            ConfirmRemovePrimary(rule, primary);
                            Event.current.Use();
                            break;
                        }

                        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition))
                        {
                            dragCellKey = rule.Cell;
                            globalClickCell = rule.Cell;
                            globalDragStarted = false;
                            globalDoubleClick = Event.current.clickCount >= 2;
                            dragCellTargetIndex = set.Cells.IndexOf(rule);
                        }
                        else if (dragCellKey.HasValue && Event.current.type == EventType.MouseDrag
                            && row.Contains(Event.current.mousePosition)
                            && dragCellKey.Value != rule.Cell)
                        {
                            globalDragStarted = true;
                            EquipmentSetEditing.MoveCell(set, dragCellKey.Value, set.Cells.IndexOf(rule));
                            dragCellTargetIndex = set.Cells.IndexOf(rule);
                            dirty = true;
                            Event.current.Use();
                        }
                        else if (Event.current.type == EventType.MouseUp)
                        {
                            if (globalClickCell.HasValue && !globalDragStarted)
                            {
                                if (Event.current.shift)
                                {
                                    if (!selectedCells.Add(globalClickCell.Value))
                                    {
                                        selectedCells.Remove(globalClickCell.Value);
                                    }
                                }
                                else
                                {
                                    selectedCells.Clear();
                                    selectedCells.Add(globalClickCell.Value);
                                    SelectTabForCell(globalClickCell.Value);
                                }
                                metadataState.SelectedDefName = primary.DefName;
                                if (globalDoubleClick)
                                {
                                    addedGlobal = false;
                                }
                            }
                            dragCellKey = null;
                            globalClickCell = null;
                            globalDragStarted = false;
                            globalDoubleClick = false;
                            dragCellTargetIndex = -1;
                        }

                        UiCard.Draw(row, DefLabel(primary.DefName), sub, selected,
                            ApparelIconResolver.IconOf(primary.DefName),
                            Mouse.IsOver(row) ? BuildApparelTooltip(primary.DefName, cellName, rule.Alternatives.Count, order, true) : null,
                            outline, selected ? UiColors.PinnedGreen : (hovered ? UiColors.CellHover : null));

                        if (dragCellKey.HasValue && dragCellTargetIndex == set.Cells.IndexOf(rule))
                        {
                            Color old = GUI.color;
                            GUI.color = UiColors.DisabledText;
                            Widgets.Label(new Rect(row.xMax - 18f, row.y + 4f, 14f, 20f), "≡");
                            GUI.color = old;
                        }
                    }
                }, true, Mathf.Max(list.width, 240f));
        }

        private void ConfirmRemovePrimary(CellRule rule, CellAlternative primary)
        {
            if (set == null || rule == null || primary == null)
            {
                return;
            }

            string cellName = RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                T("OrderedWork.Equipment.Editor.RemoveItemConfirm", "Remove this cell and the matching apparel from other cells?") + "\n"
                    + cellName,
                delegate
                {
                    int removed = EquipmentSetEditing.RemoveTargetAndSharedItems(set, rule.Cell);
                    selectedCells.RemoveWhere(cell => !set.Cells.Any(value => value.Cell == cell));
                    if (selectedCells.Count == 0)
                    {
                        addedGlobal = true;
                    }
                    dirty = true;
                    if (removed > 0)
                    {
                        OrderedWorkMod.DebugLog("Removed " + removed + " equipment cell(s) for target "
                            + primary.DefName + ".", OrderedWorkLogCategory.Equipment);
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

            UiScrollPane.Draw(list, ref addedScroll, Mathf.Max(list.height, alternatives.Count * 32f + 4f), addedScrollOwner,
                delegate(Rect view)
                {
                    UiRows rows = new UiRows(view, 28f, 4f);
                    for (int i = 0; i < alternatives.Count; i++)
                    {
                        string defName = alternatives[i];
                        Rect row = rows.Next();
                        if ((Event.current.type == EventType.MouseDown && Event.current.button == 1
                                || Event.current.type == EventType.MouseDown && Event.current.button == 0
                                && Event.current.clickCount >= 2)
                            && row.Contains(Event.current.mousePosition))
                        {
                            if (set.PrimaryEquipmentAlternatives != null)
                            {
                                set.PrimaryEquipmentAlternatives.RemoveAll(value =>
                                    string.Equals(value, defName, StringComparison.Ordinal));
                                set.PrimaryEquipmentDefName = set.PrimaryEquipmentAlternatives.FirstOrDefault();
                            }
                            dirty = true;
                            metadataState.SelectedDefName = null;
                            Event.current.Use();
                            break;
                        }
                        if (UiCard.Draw(row, DefLabel(defName), null, false,
                            ApparelIconResolver.IconOf(defName),
                            Mouse.IsOver(row) ? BuildWeaponTooltip(defName) : null,
                            ItemOutline(defName), ItemFill(defName)))
                        {
                            metadataState.SelectedDefName = defName;
                        }
                    }
                }, true, Mathf.Max(list.width, 240f));
        }

        private void DrawAddedLocal(Rect list)
        {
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

            UiScrollPane.Draw(list, ref addedScroll, Mathf.Max(list.height, alternatives.Count * 32f + 4f), addedScrollOwner, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, 28f, 4f);
                for (int i = 0; i < alternatives.Count; i++)
                {
                    CellAlternative alternative = alternatives[i];
                    Rect row = rows.Next();
                    string sub = DefLabel(alternative.DefName);
                    if (Mouse.IsOver(row))
                    {
                        previewDefName = alternative.DefName;
                        metadataState.HoverDefName = alternative.DefName;
                        if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? footprint))
                        {
                            previewCells = new HashSet<ApparelSlotKey>(footprint.Cells);
                        }
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && row.Contains(Event.current.mousePosition))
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
                        dragAddedDefName = null;
                        dragAddedTargetIndex = -1;
                        Event.current.Use();
                        break;
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                        && Event.current.clickCount >= 2 && row.Contains(Event.current.mousePosition))
                    {
                        if (catalog.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? doubleFootprint))
                        {
                            EquipmentSetEditing.RemoveByFootprint(set, alternative.DefName, doubleFootprint);
                            dirty = true;
                            Event.current.Use();
                            break;
                        }
                    }

                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition))
                    {
                        dragAddedDefName = alternative.DefName;
                        dragAddedTargetIndex = i;
                        metadataState.SelectedDefName = alternative.DefName;
                    }
                    else if (dragAddedDefName != null && Event.current.type == EventType.MouseDrag
                        && row.Contains(Event.current.mousePosition)
                        && !string.Equals(dragAddedDefName, alternative.DefName, StringComparison.Ordinal))
                    {
                        MoveAlternativeInSelection(dragAddedDefName, i);
                        dragAddedTargetIndex = i;
                        Event.current.Use();
                    }
                    else if (Event.current.type == EventType.MouseUp)
                    {
                        dragAddedDefName = null;
                        dragAddedTargetIndex = -1;
                    }

                    Color? outline = dragAddedTargetIndex == i && dragAddedDefName != null
                        ? UiColors.SelectionGreen
                        : ItemOutline(alternative.DefName);
                    if (UiCard.Draw(row, sub, null, false, ApparelIconResolver.IconOf(alternative.DefName),
                        Mouse.IsOver(row) ? BuildApparelTooltip(alternative.DefName, null, alternatives.Count, 0, true) : null, outline, ItemFill(alternative.DefName)))
                    {
                        metadataState.SelectedDefName = alternative.DefName;
                    }
                    Color oldColor = GUI.color;
                    GUI.color = UiColors.DisabledText;
                    Widgets.Label(new Rect(row.xMax - 18f, row.y + 4f, 14f, 20f), "≡");
                    GUI.color = oldColor;
                }
            }, true, Mathf.Max(list.width, 240f));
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
            string term = (addedSearch ?? "").Trim();
            List<CellRule> visible = new List<CellRule>();
            List<List<CellAlternative>> items = new List<List<CellAlternative>>();
            float contentHeight = 4f;
            foreach (CellRule rule in rules)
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
                contentHeight += 22f + alternatives.Count * 32f;
            }

            if (visible.Count == 0)
            {
                Widgets.Label(list, T("OrderedWork.Equipment.Editor.NoAdded", "No alternatives added."));
                return;
            }

            UiScrollPane.Draw(list, ref addedScroll, contentHeight, addedScrollOwner, delegate(Rect view)
            {
                float y = 2f;
                for (int r = 0; r < visible.Count; r++)
                {
                    CellRule rule = visible[r];
                    string cellName = "#" + (set.Cells.IndexOf(rule) + 1) + "  "
                        + RowLabel(rule.Cell.BodyPartGroupDefName) + " · " + LayerLabel(rule.Cell.ApparelLayerDefName);
                    Rect header = new Rect(0f, y, view.width, 20f);
                    Widgets.Label(header, cellName);
                    if (Widgets.ButtonInvisible(header))
                    {
                        selectedCells.Clear();
                        selectedCells.Add(rule.Cell);
                        SelectTabForCell(rule.Cell);
                        metadataState.SelectedDefName = rule.Alternatives.FirstOrDefault()?.DefName;
                    }
                    y += 22f;

                    foreach (CellAlternative alternative in items[r])
                    {
                        Rect row = new Rect(0f, y, view.width, 30f);
                        if (UiCard.Draw(row, DefLabel(alternative.DefName), null, false,
                            ApparelIconResolver.IconOf(alternative.DefName),
                            Mouse.IsOver(row) ? BuildApparelTooltip(alternative.DefName, null, 0, 0, true) : null,
                            Mouse.IsOver(row) ? UiColors.AvailableHighlight : null))
                        {
                            selectedCells.Clear();
                            selectedCells.Add(rule.Cell);
                            SelectTabForCell(rule.Cell);
                            metadataState.SelectedDefName = alternative.DefName;
                        }
                        y += 32f;
                    }
                }
            }, true, Mathf.Max(list.width, 260f));
        }
    }
}
