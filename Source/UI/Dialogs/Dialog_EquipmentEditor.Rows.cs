using System;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    public sealed partial class Dialog_EquipmentEditor
    {
        /// <summary>
        /// Candidate card used by the Available/candidate lists. Hover tracking lives
        /// here so every candidate list gets the same hint.
        /// </summary>
        private bool DrawCandidateCard(Rect row, string defName, string label, string? tooltip, bool hovered)
        {
            if (hovered)
            {
                metadataState.HoverDefName = defName;
            }
            tooltip = WithCandidateStateTooltip(tooltip, defName);
            bool clicked = UiCard.Draw(row, label, null, false,
                ApparelIconResolver.IconOf(defName), tooltip,
                ItemOutline(defName), ItemFill(defName));
            EquipmentCandidateEvaluation? evaluation = effectivePlan?.EvaluateCandidate(defName);
            DrawStateStrip(row, CandidateStateColor(defName));
            if (evaluation != null && !string.IsNullOrWhiteSpace(evaluation.Blocker))
            {
                if (evaluation.Color == EquipmentCandidateColor.Blue)
                {
                    DrawPrimaryBadge(row, evaluation.Blocker, 4f);
                }
                else if (evaluation.Color == EquipmentCandidateColor.Yellow)
                {
                    DrawBlockedBadge(row, evaluation.Blocker, 4f);
                }
            }
            return clicked;
        }

        private Color? CandidateStateColor(string defName)
        {
            if (effectivePlan == null)
            {
                return null;
            }

            switch (effectivePlan.EvaluateCandidate(defName).Color)
            {
                case EquipmentCandidateColor.Green:
                    return UiColors.SelectionGreen;
                case EquipmentCandidateColor.Blue:
                    return UiColors.CompareBlue;
                case EquipmentCandidateColor.Yellow:
                    return UiColors.WarningText;
                default:
                    return null;
            }
        }

        private string? WithCandidateStateTooltip(string? tooltip, string defName)
        {
            if (effectivePlan == null)
            {
                return tooltip;
            }

            EquipmentCandidateEvaluation evaluation = effectivePlan.EvaluateCandidate(defName);
            string line;
            switch (evaluation.Color)
            {
                case EquipmentCandidateColor.Green:
                    line = T("OrderedWork.Equipment.Editor.AvailableAdd", "Can be added");
                    break;
                case EquipmentCandidateColor.Blue:
                    line = T("OrderedWork.Equipment.Editor.AvailableFallback", "Would be a fallback");
                    if (!string.IsNullOrWhiteSpace(evaluation.Blocker))
                    {
                        line += "\n" + T("OrderedWork.Equipment.Editor.BlockedBy", "Blocked by") + " "
                            + DefLabel(evaluation.Blocker);
                    }
                    break;
                case EquipmentCandidateColor.Yellow:
                    line = T("OrderedWork.Equipment.Editor.AvailableBlocked", "Blocked by the current set");
                    if (!string.IsNullOrWhiteSpace(evaluation.Blocker))
                    {
                        line += "\n" + T("OrderedWork.Equipment.Editor.BlockedBy", "Blocked by") + " "
                            + DefLabel(evaluation.Blocker);
                    }
                    break;
                default:
                    return tooltip;
            }

            return (tooltip ?? "") + "\n" + line;
        }

        /// <summary>
        /// Local row used by the Added lists. It keeps the local contract (name, order
        /// and optional drag handle) while sharing the card chrome. Callers draw extras
        /// such as quantity buttons or the match marker.
        /// </summary>
        private bool DrawLocalRow(Rect row, string defName, string label, string? tooltip, bool hovered,
            bool dragging, bool showDragHandle, bool interactive = true, Color? stateColor = null,
            string? primaryDefName = null)
        {
            if (hovered)
            {
                metadataState.HoverDefName = defName;
            }
            Color? outline = dragging
                ? UiColors.SelectionGreen
                : (metadataState.Compare && string.Equals(metadataState.CompareDefName, defName, StringComparison.Ordinal)
                    ? UiColors.CompareBlue
                    : (hovered ? UiColors.AvailableHighlight : null));
            tooltip = WithPieceStateTooltip(tooltip, defName, stateColor);
            bool clicked = UiCard.Draw(row, label, null, false,
                ApparelIconResolver.IconOf(defName), tooltip, outline, ItemFill(defName), interactive);
            DrawStateStrip(row, stateColor ?? PieceStateColor(defName));
            if (stateColor.HasValue && !string.IsNullOrWhiteSpace(primaryDefName))
            {
                DrawPrimaryBadge(row, primaryDefName, showDragHandle ? 36f : 4f);
            }
            if (showDragHandle)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.DisabledText;
                Widgets.Label(new Rect(row.xMax - 18f, row.y + 4f, 14f, 20f), "≡");
                GUI.color = previous;
            }
            return clicked;
        }

        private Color? PieceStateColor(string defName)
        {
            if (effectivePlan == null ||
                !effectivePlan.Analysis.PieceStates.TryGetValue(defName, out EquipmentPieceState? state) ||
                state == null)
            {
                return null;
            }

            switch (state.Color)
            {
                case EquipmentPieceColor.Green:
                    return UiColors.SelectionGreen;
                case EquipmentPieceColor.Blue:
                    return UiColors.CompareBlue;
                default:
                    return null;
            }
        }

        private Color? LocalAlternativeColor(CellRule? rule, string defName)
        {
            if (rule != null &&
                effectivePlan != null &&
                effectivePlan.ByCell.TryGetValue(rule.Cell, out EquipmentSelection? selected) &&
                selected != null &&
                string.Equals(selected.DefName, defName, StringComparison.Ordinal))
            {
                return selected.Priority > 0 ? UiColors.CompareBlue : UiColors.SelectionGreen;
            }

            return PieceStateColor(defName);
        }

        private string? LocalPrimaryDef(CellRule? rule, string defName)
        {
            if (rule == null || effectivePlan == null)
            {
                return null;
            }

            if (effectivePlan.Cells.TryGetValue(rule.Cell, out EquipmentCellState? cellState) &&
                cellState != null &&
                cellState.Kind == EquipmentCellStateKind.Interference &&
                !string.IsNullOrWhiteSpace(cellState.DefName))
            {
                return cellState.DefName;
            }

            effectivePlan.ByCell.TryGetValue(rule.Cell, out EquipmentSelection? selected);
            CellAlternative? first = rule.Alternatives.OrderBy(value => value.Priority).FirstOrDefault();
            if (selected != null && string.Equals(selected.DefName, defName, StringComparison.Ordinal))
            {
                return first != null && !string.Equals(first.DefName, defName, StringComparison.Ordinal)
                    ? first.DefName
                    : null;
            }

            if (selected != null && !string.IsNullOrWhiteSpace(selected.DefName))
            {
                return selected.DefName;
            }

            return first != null && !string.Equals(first.DefName, defName, StringComparison.Ordinal)
                ? first.DefName
                : null;
        }

        private static void DrawPrimaryBadge(Rect row, string? defName, float rightPadding)
        {
            DrawCornerBadge(row, defName, rightPadding,
                T("OrderedWork.Equipment.Editor.Primary", "Primary"), UiColors.CompareBlueFill);
        }

        private static void DrawBlockedBadge(Rect row, string? defName, float rightPadding)
        {
            DrawCornerBadge(row, defName, rightPadding,
                T("OrderedWork.Equipment.Editor.BlockedBy", "Blocked by"), UiColors.PreviewWarningFill);
        }

        private static void DrawSubstituteBadge(Rect row, string? defName, float rightPadding)
        {
            DrawCornerBadge(row, defName, rightPadding,
                T("OrderedWork.Equipment.Editor.Substitute", "Substitute"), UiColors.CompareBlueFill);
        }

        private static void DrawReservedBadge(Rect row, string? defName, float rightPadding)
        {
            DrawCornerBadge(row, defName, rightPadding,
                T("OrderedWork.Equipment.Editor.ReservedBy", "Reserved by"), UiColors.PreviewWarningFill);
        }

        private static void DrawCellCornerBadge(Rect cell, string? defName, string label, Color background)
        {
            if (string.IsNullOrWhiteSpace(defName))
            {
                return;
            }

            Rect badge = new Rect(
                cell.xMax - EquipmentUiMetrics.CellCornerBadgeInset,
                cell.y + EquipmentUiMetrics.CellCornerBadgeTop,
                EquipmentUiMetrics.CornerBadgeSize,
                EquipmentUiMetrics.CornerBadgeSize);
            Widgets.DrawBoxSolid(badge, background);
            Texture2D? icon = ApparelIconResolver.IconOf(defName);
            if (icon != null)
            {
                GUI.DrawTexture(badge, icon, ScaleMode.ScaleToFit, true);
            }
            TooltipHandler.TipRegion(badge, label + " " + DefLabel(defName));
        }

        private static void DrawCornerBadge(Rect row, string? defName, float rightPadding, string label,
            Color background)
        {
            if (string.IsNullOrWhiteSpace(defName))
            {
                return;
            }

            Rect badge = new Rect(
                row.xMax - rightPadding - EquipmentUiMetrics.CornerBadgeSize,
                row.y + (row.height - EquipmentUiMetrics.CornerBadgeSize) / 2f,
                EquipmentUiMetrics.CornerBadgeSize,
                EquipmentUiMetrics.CornerBadgeSize);
            Widgets.DrawBoxSolid(badge, background);
            Texture2D? icon = ApparelIconResolver.IconOf(defName);
            if (icon != null)
            {
                GUI.DrawTexture(badge, icon, ScaleMode.ScaleToFit, true);
            }
            TooltipHandler.TipRegion(badge, label + " " + DefLabel(defName));
        }

        private static void DrawStateStrip(Rect row, Color? color)
        {
            if (!color.HasValue)
            {
                return;
            }

            Widgets.DrawBoxSolid(
                new Rect(
                    row.x + EquipmentUiMetrics.StateStripInset,
                    row.y + EquipmentUiMetrics.StateStripVertical,
                    EquipmentUiMetrics.StateStripWidth,
                    Mathf.Max(0f, row.height - EquipmentUiMetrics.StateStripVertical * 2f)),
                color.Value);
        }

        private void DrawCellStateStrip(Rect row, ApparelSlotKey cell)
        {
            if (effectivePlan == null ||
                !effectivePlan.Cells.TryGetValue(cell, out EquipmentCellState? state) ||
                state == null)
            {
                return;
            }

            Color? color = state.Kind switch
            {
                EquipmentCellStateKind.Direct => UiColors.SelectionGreen,
                EquipmentCellStateKind.Alternative => UiColors.CompareBlue,
                EquipmentCellStateKind.Interference => UiColors.WarningText,
                _ => null
            };
            DrawStateStrip(row, color);
        }

        private string? WithPieceStateTooltip(string? tooltip, string defName, Color? stateColor = null)
        {
            Color? color = stateColor ?? PieceStateColor(defName);
            if (!color.HasValue)
            {
                return tooltip;
            }

            string line = color == UiColors.SelectionGreen
                ? T("OrderedWork.Equipment.Editor.PieceEquipped", "Equipped")
                : T("OrderedWork.Equipment.Editor.PieceFallback", "Fallback");
            return (tooltip ?? "") + "\n" + line;
        }
    }
}
