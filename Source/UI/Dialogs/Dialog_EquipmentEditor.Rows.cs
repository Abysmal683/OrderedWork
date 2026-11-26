using System;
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
            DrawStateStrip(row, CandidateStateColor(defName));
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
                case EquipmentPieceColor.Green:
                    return UiColors.SelectionGreen;
                case EquipmentPieceColor.Blue:
                    return UiColors.CompareBlue;
                case EquipmentPieceColor.Red:
                    return UiColors.ConfirmDanger;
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
                case EquipmentPieceColor.Green:
                    line = T("OrderedWork.Equipment.Editor.AvailableAdd", "Can be added");
                    break;
                case EquipmentPieceColor.Blue:
                    line = T("OrderedWork.Equipment.Editor.AvailableFallback", "Would be a fallback");
                    break;
                case EquipmentPieceColor.Red:
                    line = T("OrderedWork.Equipment.Editor.AvailableConflict", "Conflicts with the current set");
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
            bool dragging, bool showDragHandle, bool interactive = true, Color? stateColor = null)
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
                case EquipmentPieceColor.Red:
                    return UiColors.ConfirmDanger;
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

        private static void DrawStateStrip(Rect row, Color? color)
        {
            if (!color.HasValue)
            {
                return;
            }

            Widgets.DrawBoxSolid(
                new Rect(row.x + 1f, row.y + 2f, 3f, Mathf.Max(0f, row.height - 4f)),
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
                EquipmentCellStateKind.Conflict => UiColors.ConfirmDanger,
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

            string line;
            if (color == UiColors.SelectionGreen)
            {
                line = T("OrderedWork.Equipment.Editor.PieceEquipped", "Equipped");
            }
            else if (color == UiColors.CompareBlue)
            {
                line = T("OrderedWork.Equipment.Editor.PieceFallback", "Fallback");
            }
            else
            {
                line = T("OrderedWork.Equipment.Editor.PieceBlocked", "Cannot equip");
            }

            string result = (tooltip ?? "") + "\n" + line;
            if (color == UiColors.ConfirmDanger &&
                effectivePlan != null &&
                effectivePlan.Analysis.PieceStates.TryGetValue(defName, out EquipmentPieceState? state) &&
                state != null &&
                !string.IsNullOrWhiteSpace(state.Blocker))
            {
                result += "\n" + T("OrderedWork.Equipment.Editor.BlockedBy", "Blocked by") + " " + DefLabel(state.Blocker);
            }
            return result;
        }
    }
}
