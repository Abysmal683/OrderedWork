using System;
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
            return UiCard.Draw(row, label, null, false,
                ApparelIconResolver.IconOf(defName), tooltip,
                ItemOutline(defName), ItemFill(defName));
        }

        /// <summary>
        /// Local row used by the Added lists. It keeps the local contract (name, order
        /// and optional drag handle) while sharing the card chrome. Callers draw extras
        /// such as quantity buttons or the match marker.
        /// </summary>
        private bool DrawLocalRow(Rect row, string defName, string label, string? tooltip, bool hovered,
            bool dragging, bool showDragHandle, bool interactive = true)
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
            bool clicked = UiCard.Draw(row, label, null, false,
                ApparelIconResolver.IconOf(defName), tooltip, outline, ItemFill(defName), interactive);
            if (showDragHandle)
            {
                Color previous = GUI.color;
                GUI.color = UiColors.DisabledText;
                Widgets.Label(new Rect(row.xMax - 18f, row.y + 4f, 14f, 20f), "≡");
                GUI.color = previous;
            }
            return clicked;
        }
    }
}
