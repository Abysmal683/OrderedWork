using OrderedWork.Core;
using OrderedWork.Localization;
using OrderedWork.UI.Layout;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>Presentation-only mapping for the tag status used by set rows.</summary>
    public static class EquipmentTagStatusView
    {
        public static EquipmentTagStatus Aggregate(EquipmentTagState? state)
        {
            if (state == null)
            {
                return EquipmentTagStatus.Inactive;
            }
            EquipmentTagStatus apparel = LampStatus(state.Coverage, state.FunctionActive);
            EquipmentTagStatus primary = LampStatus(state.PrimaryCoverage, state.FunctionActive);
            EquipmentTagStatus inventory = LampStatus(state.InventoryCoverage, state.FunctionActive);
            return Combine(apparel, Combine(primary, inventory));
        }

        public static string Label(EquipmentTagState? state)
        {
            if (state == null)
            {
                return "";
            }
            switch (Aggregate(state))
            {
                case EquipmentTagStatus.Complete:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Complete", "Complete");
                case EquipmentTagStatus.Contributing:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Contributing", "Contributing");
                case EquipmentTagStatus.Pending:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Pending", "Pending");
                case EquipmentTagStatus.Paused:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Paused", "Paused");
                default:
                    return " · " + OrderedWorkText.T("OrderedWork.Equipment.TagStatus.Inactive", "Inactive");
            }
        }

        public static Color? RowColor(EquipmentTagState? state)
        {
            if (state == null)
            {
                return null;
            }
            return Aggregate(state) switch
            {
                EquipmentTagStatus.Complete => UiColors.SelectionGreen,
                EquipmentTagStatus.Contributing => UiColors.WarningText,
                EquipmentTagStatus.Pending => UiColors.CompareBlue,
                EquipmentTagStatus.Paused => UiColors.CompareBlue,
                _ => null
            };
        }

        public static void DrawLamps(Rect row, EquipmentTagState? state)
        {
            if (state == null)
            {
                return;
            }

            EquipmentTagStatus apparel = LampStatus(state.Coverage, state.FunctionActive);
            EquipmentTagStatus primary = LampStatus(state.PrimaryCoverage, state.FunctionActive);
            EquipmentTagStatus inventory = LampStatus(state.InventoryCoverage, state.FunctionActive);
            EquipmentTagStatus supplies = Combine(primary, inventory);
            float size = 12f;
            float gap = 3f;
            float x = row.xMax - (size * 2f + gap + 4f);
            float y = row.y + (row.height - size) * 0.5f;
            DrawLamp(new Rect(x, y, size, size), apparel,
                T("OrderedWork.Equipment.Lamp.ApparelShort", "A"));
            DrawLamp(new Rect(x + size + gap, y, size, size), supplies,
                T("OrderedWork.Equipment.Lamp.PrimaryInventoryShort", "P"));

            TooltipHandler.TipRegion(row, BuildTooltip(state, apparel, supplies));
        }

        private static string BuildTooltip(EquipmentTagState state,
            EquipmentTagStatus apparel, EquipmentTagStatus supplies)
        {
            string result = T("OrderedWork.Equipment.TagTooltip.Overall", "Overall") + ": "
                + StatusText(Aggregate(state));
            result += "\n" + T("OrderedWork.Equipment.Lamp.Apparel", "Apparel") + ": "
                + StatusText(apparel);
            if (state.DesiredCells > 0)
            {
                result += " (" + T("OrderedWork.Equipment.TagTooltip.Cells", "cells") + " "
                    + (state.WornCells + state.ForcedCells) + "/" + state.DesiredCells + ")";
            }
            result += "\n" + T("OrderedWork.Equipment.Lamp.PrimaryInventory",
                "Primary + inventory") + ": " + StatusText(supplies);
            if (state.ForcedCells > 0)
            {
                result += "\n" + T("OrderedWork.Equipment.TagTooltip.Forced",
                    "Forced cells") + ": " + state.ForcedCells;
            }
            if (state.PendingCells > 0)
            {
                result += "\n" + T("OrderedWork.Equipment.TagTooltip.Pending",
                    "Pending cells") + ": " + state.PendingCells;
            }
            if (state.BlockedCells > 0)
            {
                result += "\n" + T("OrderedWork.Equipment.TagTooltip.Blocked",
                    "Blocked cells") + ": " + state.BlockedCells;
            }
            return result;
        }

        private static void DrawLamp(Rect rect, EquipmentTagStatus status, string label)
        {
            Color color = status switch
            {
                EquipmentTagStatus.Complete => UiColors.SelectionGreen,
                EquipmentTagStatus.Contributing => UiColors.WarningText,
                EquipmentTagStatus.Pending => UiColors.CompareBlue,
                EquipmentTagStatus.Paused => UiColors.CompareBlue,
                _ => UiColors.DisabledText
            };
            Color old = GUI.color;
            GUI.color = color;
            Widgets.DrawBoxSolid(rect, color);
            GUI.color = Color.white;
            Widgets.DrawBox(rect, 1);
            TextAnchor oldAnchor = Text.Anchor;
            GameFont oldFont = Text.Font;
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Tiny;
            GUI.color = Color.black;
            Widgets.Label(rect, label);
            GUI.color = old;
            Text.Anchor = oldAnchor;
            Text.Font = oldFont;
        }

        private static string StatusText(EquipmentTagStatus status)
        {
            return T("OrderedWork.Equipment.TagStatus." + status, status.ToString());
        }

        private static EquipmentTagStatus LampStatus(EquipmentTagCoverage coverage,
            bool functionActive)
        {
            return coverage switch
            {
                EquipmentTagCoverage.Complete => EquipmentTagStatus.Complete,
                EquipmentTagCoverage.Contributing => EquipmentTagStatus.Contributing,
                EquipmentTagCoverage.Pending => functionActive
                    ? EquipmentTagStatus.Pending : EquipmentTagStatus.Paused,
                _ => EquipmentTagStatus.Inactive
            };
        }

        private static EquipmentTagStatus Combine(EquipmentTagStatus left,
            EquipmentTagStatus right)
        {
            if (left == EquipmentTagStatus.Paused || right == EquipmentTagStatus.Paused)
            {
                return EquipmentTagStatus.Paused;
            }
            if (left == EquipmentTagStatus.Pending || right == EquipmentTagStatus.Pending)
            {
                return EquipmentTagStatus.Pending;
            }
            if (left == EquipmentTagStatus.Complete && right == EquipmentTagStatus.Complete)
            {
                return EquipmentTagStatus.Complete;
            }
            if (left == EquipmentTagStatus.Inactive && right == EquipmentTagStatus.Inactive)
            {
                return EquipmentTagStatus.Inactive;
            }
            return EquipmentTagStatus.Contributing;
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}
