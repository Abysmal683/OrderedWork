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
    {        private int ExecutionIndex(ApparelSlotKey cell)
        {
            if (set?.ExecutionOrder == null)
            {
                return -1;
            }

            return set.ExecutionOrder.FindIndex(entry =>
                entry != null && entry.Kind == EquipmentEntryKind.ApparelCell && entry.Cell == cell);
        }

        private int ExecutionOrderNumber(ApparelSlotKey cell)
        {
            int index = ExecutionIndex(cell);
            return index < 0 ? 0 : index + 1;
        }

        private void SelectTabForCell(ApparelSlotKey cell)
        {
            if (layout == null || !layout.TryGetCell(cell, out EquipmentViewCell? view) || view == null)
            {
                return;
            }

            for (int i = 0; i < layout.Tabs.Count; i++)
            {
                if (string.Equals(layout.Tabs[i].Id, view.TabId, StringComparison.Ordinal))
                {
                    selectedTab = i;
                    return;
                }
            }
        }

        private void DrawGrid(Rect area)
        {
            if (layout == null || layout.Tabs.Count == 0)
            {
                return;
            }

            BuildEffectivePlanIfNeeded();
            if (effectivePlan == null)
            {
                return;
            }
            EquipmentViewTab tab = layout.Tabs[Mathf.Clamp(selectedTab, 0, layout.Tabs.Count - 1)];
            int maxCells = tab.Rows.Count == 0 ? 1 : tab.Rows.Max(row => row.Cells.Count);
            float cellSize = Mathf.Clamp((area.width - 116f) / Mathf.Max(1, maxCells) - 6f, 28f, 48f);
            float contentHeight = Mathf.Max(area.height, tab.Rows.Count * (cellSize + 10f) + 6f);
            float contentWidth = 110f + maxCells * (cellSize + 6f);
            UiScrollPane.Draw(area, ref gridScroll, contentHeight, gridScrollOwner, delegate(Rect view)
            {
                UiRows rows = new UiRows(new Rect(0f, 4f, view.width, view.height - 4f), cellSize, 10f);
                int rowIndex = 0;
                foreach (EquipmentViewRow row in tab.Rows)
                {
                    Rect rowRect = rows.Next();
                    if ((rowIndex++ & 1) == 1)
                    {
                        Widgets.DrawBoxSolid(rowRect, UiColors.RowZebra);
                    }
                    Rect labelRect = new Rect(rowRect.x + 6f, rowRect.y + 14f, 96f, 24f);
                    Widgets.Label(labelRect, RowLabel(row.Id));
                    Rect cellsArea = new Rect(rowRect.x + 106f, rowRect.y, Mathf.Max(0f, rowRect.width - 110f), cellSize);
                    for (int i = 0; i < row.Cells.Count; i++)
                    {
                        ApparelSlotKey cell = row.Cells[i];
                        Rect cellRect = UiGrid.Cell(cellsArea, i, cellSize, 6f);
                        DrawCell(cellRect, cell);
                    }
                }
            }, true, contentWidth);
        }

        private void DrawCell(Rect rect, ApparelSlotKey cell)
        {
            bool selected = selectedCells.Contains(cell);
            CellRule? rule = set?.Cells.FirstOrDefault(value => value.Cell == cell);
            int count = rule?.Alternatives.Count ?? 0;
            CellAlternative? first = rule?.Alternatives.OrderBy(value => value.Priority).FirstOrDefault();
            int ruleOrder = rule == null ? 0 : ExecutionOrderNumber(rule.Cell);
            bool previewActive = previewCells != null || metadataState.HoverDefName != null;
            bool preview = previewActive && previewCells != null && previewCells.Contains(cell);
            bool previewContains = preview && !string.IsNullOrWhiteSpace(previewDefName)
                && rule != null
                && rule.Alternatives.Any(value =>
                    string.Equals(value.DefName, previewDefName, StringComparison.Ordinal));
            bool previewIsFirst = preview && first != null
                && string.Equals(first.DefName, previewDefName, StringComparison.Ordinal);
            bool previewBlocked = preview && !string.IsNullOrWhiteSpace(previewDefName)
                && catalog.Footprints.TryGetValue(previewDefName, out ApparelFootprint? previewFootprint)
                && previewFootprint != null
                && previewFootprint.BlockedCells.Contains(cell)
                && !previewFootprint.Cells.Contains(cell);
            EquipmentCellState? persistent = null;
            if (effectivePlan != null && effectivePlan.Cells.TryGetValue(cell, out EquipmentCellState? found)
                && found != null)
            {
                persistent = found;
            }
            EquipmentSelection? chosen = null;
            if (effectivePlan != null)
            {
                effectivePlan.ByCell.TryGetValue(cell, out chosen);
            }
            string? shownDef = preview ? previewDefName : (chosen?.DefName ?? first?.DefName);
            bool hovered = Mouse.IsOver(rect);
            Color? outline = preview
                ? null
                : (selected ? UiColors.SelectionGreen : (hovered ? UiColors.AvailableHighlight : null));
            Color fill;
            if (preview)
            {
                fill = previewBlocked || (!previewIsFirst && (previewContains || count > 0))
                    ? UiColors.PreviewWarningFill
                    : UiColors.PreviewFill;
            }
            else if (previewActive)
            {
                fill = hovered ? UiColors.CellHover : UiColors.Card;
            }
            else if (persistent != null)
            {
                switch (persistent.Kind)
                {
                    case EquipmentCellStateKind.Direct:
                        fill = UiColors.PreviewFill;
                        break;
                    case EquipmentCellStateKind.Alternative:
                        fill = UiColors.CompareBlueFill;
                        break;
                    case EquipmentCellStateKind.Interference:
                        fill = UiColors.PreviewWarningFill;
                        break;
                    case EquipmentCellStateKind.Hole:
                        fill = UiColors.Card;
                        break;
                    default:
                        fill = hovered ? UiColors.CellHover : UiColors.Card;
                        break;
                }
            }
            else
            {
                fill = selected ? UiColors.PinnedGreen : (hovered ? UiColors.CellHover : UiColors.Card);
            }
            string cellName = RowLabel(cell.BodyPartGroupDefName) + " · " + LayerLabel(cell.ApparelLayerDefName);
            string? tooltip = (hovered || selected) ? BuildApparelTooltip(shownDef, cellName, count, ruleOrder) : null;
            if ((hovered || selected) && persistent?.Kind == EquipmentCellStateKind.Hole)
            {
                tooltip = (tooltip ?? "") + "\n"
                    + T("OrderedWork.Equipment.Editor.Hole", "Hole");
                if (!string.IsNullOrWhiteSpace(persistent.Blocker))
                {
                    tooltip += "\n" + T("OrderedWork.Equipment.Editor.BlockedBy", "Blocked by") + " "
                        + DefLabel(persistent.Blocker);
                }
            }

            Widgets.DrawBoxSolid(rect, fill);
            Widgets.DrawBox(rect, selected ? 2 : 1);
            if (outline.HasValue)
            {
                Color previous = GUI.color;
                GUI.color = outline.Value;
                Widgets.DrawBox(UiInset.All(rect, 2f), 2);
                GUI.color = previous;
            }
            if (!string.IsNullOrEmpty(tooltip))
            {
                TooltipHandler.TipRegion(rect, tooltip);
            }

            Texture2D? icon = shownDef == null ? null : ApparelIconResolver.IconOf(shownDef);
            if (icon != null)
            {
                float iconSize = Mathf.Max(12f, Mathf.Min(rect.width, rect.height) - 14f);
                GUI.DrawTexture(new Rect(rect.x + (rect.width - iconSize) * 0.5f,
                    rect.y + (rect.height - iconSize) * 0.5f, iconSize, iconSize), icon,
                    ScaleMode.ScaleToFit, true);
            }
            else if (first == null && count == 0)
            {
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                Color old = GUI.color;
                GUI.color = UiColors.DisabledText;
                Rect partRect = new Rect(rect.x + 2f, rect.y + 3f, Mathf.Max(0f, rect.width - 4f), 14f);
                Rect layerRect = new Rect(rect.x + 2f, rect.y + 17f, Mathf.Max(0f, rect.width - 4f), 14f);
                Widgets.LabelEllipses(partRect, RowLabel(cell.BodyPartGroupDefName));
                Widgets.LabelEllipses(layerRect, LayerLabel(cell.ApparelLayerDefName));
                GUI.color = old;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
            }

            if (ruleOrder > 0)
            {
                Text.Font = GameFont.Tiny;
                Color old = GUI.color;
                GUI.color = UiColors.DisabledText;
                Widgets.Label(new Rect(rect.x + 3f, rect.y + 1f, 32f, 14f), "#" + ruleOrder);
                GUI.color = old;
                Text.Font = GameFont.Small;
            }
            if (count > 1)
            {
                Text.Font = GameFont.Tiny;
                Color old = GUI.color;
                GUI.color = UiColors.CompareBlue;
                Widgets.Label(new Rect(rect.x + 3f, rect.yMax - 16f, 23f, 14f), count.ToString());
                GUI.color = old;
                Text.Font = GameFont.Small;
            }

            if (!previewActive &&
                persistent?.Kind == EquipmentCellStateKind.Alternative &&
                first != null &&
                chosen != null &&
                !string.Equals(chosen.DefName, first.DefName, StringComparison.Ordinal))
            {
                Rect badge = new Rect(rect.xMax - 13f, rect.y + 2f, 11f, 11f);
                Widgets.DrawBoxSolid(badge, UiColors.CompareBlueFill);
                Texture2D? primaryIcon = ApparelIconResolver.IconOf(first.DefName);
                if (primaryIcon != null)
                {
                    GUI.DrawTexture(badge, primaryIcon, ScaleMode.ScaleToFit, true);
                }
                TooltipHandler.TipRegion(badge,
                    T("OrderedWork.Equipment.Editor.Primary", "Primary") + " " + DefLabel(first.DefName));
            }

            if (preview && count == 0 && !string.IsNullOrWhiteSpace(previewDefName))
            {
                Texture2D? ghost = ApparelIconResolver.IconOf(previewDefName);
                if (ghost != null)
                {
                    Color old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, 0.5f);
                    GUI.DrawTexture(UiInset.All(rect, 14f), ghost, ScaleMode.ScaleToFit);
                    GUI.color = old;
                }
            }

            if (Event.current.type == EventType.MouseDown && Event.current.button == 1
                && rect.Contains(Event.current.mousePosition))
            {
                ConfirmClearCellGlobal(cell);
                Event.current.Use();
                return;
            }

            if (Widgets.ButtonInvisible(rect))
            {
                bool additive = Event.current.shift || selectedCells.Contains(cell);
                if (additive)
                {
                    if (!selectedCells.Remove(cell))
                    {
                        selectedCells.Add(cell);
                    }
                }
                else
                {
                    selectedCells.Clear();
                    selectedCells.Add(cell);
                }

                EnterCellContext(first?.DefName);
            }
        }

        private void ConfirmClearCellGlobal(ApparelSlotKey cell)
        {
            if (set == null)
            {
                return;
            }
            CellRule? rule = set.Cells.FirstOrDefault(value => value.Cell == cell);
            CellAlternative? first = rule?.Alternatives.OrderBy(value => value.Priority).FirstOrDefault();
            if (first == null)
            {
                return;
            }
            string defName = first.DefName;
            Find.WindowStack.Add(new Dialog_MessageBox(
                T("OrderedWork.Equipment.Editor.ClearCellText",
                    "Remove this piece from every cell it occupies?") + "\n\n" + DefLabel(defName),
                T("OrderedWork.Equipment.Editor.Remove", "Remove"),
                delegate { ClearCellGlobal(cell, defName); },
                T("OrderedWork.Equipment.Editor.Cancel", "Cancel"), null,
                T("OrderedWork.Equipment.Editor.ClearCellTitle", "Remove piece"),
                true));
        }

        private void ClearCellGlobal(ApparelSlotKey cell, string defName)
        {
            if (set == null)
            {
                return;
            }
            ApparelFootprint? footprint = null;
            if (catalog != null)
            {
                catalog.Footprints.TryGetValue(defName, out footprint);
            }
            if (footprint != null)
            {
                EquipmentSetEditing.RemoveByFootprint(set, defName, footprint);
                foreach (ApparelSlotKey value in footprint.Cells)
                {
                    selectedCells.Remove(value);
                }
            }
            else
            {
                CellRule? rule = set.Cells.FirstOrDefault(value => value.Cell == cell);
                if (rule != null)
                {
                    rule.Alternatives.RemoveAll(value =>
                        string.Equals(value.DefName, defName, StringComparison.Ordinal));
                    EquipmentSetEditing.NormalizePriorities(rule);
                }
                selectedCells.Remove(cell);
            }
            if (metadataState.SelectedDefName == defName)
            {
                metadataState.SelectedDefName = null;
            }
            dirty = true;
        }
    }
}
