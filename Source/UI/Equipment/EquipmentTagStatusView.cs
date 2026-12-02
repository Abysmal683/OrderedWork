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
            float size = 10f;
            float gap = 3f;
            float x = row.xMax - (size * 2f + gap + 4f);
            float y = row.y + (row.height - size) * 0.5f;
            DrawLamp(new Rect(x, y, size, size),
                LampStatus(state.Coverage, state.FunctionActive));
            DrawLamp(new Rect(x + size + gap, y, size, size),
                LampStatus(state.PrimaryCoverage, state.FunctionActive) is EquipmentTagStatus.Complete
                    && LampStatus(state.InventoryCoverage, state.FunctionActive)
                        is EquipmentTagStatus.Complete
                    ? EquipmentTagStatus.Complete
                    : Combine(
                        LampStatus(state.PrimaryCoverage, state.FunctionActive),
                        LampStatus(state.InventoryCoverage, state.FunctionActive)));
            TooltipHandler.TipRegion(new Rect(x, y, size * 2f + gap, size),
                T("OrderedWork.Equipment.Lamp.Apparel", "Apparel") + ": "
                + T("OrderedWork.Equipment.TagStatus." + LampStatus(state.Coverage, state.FunctionActive),
                    LampStatus(state.Coverage, state.FunctionActive).ToString())
                + "\n" + T("OrderedWork.Equipment.Lamp.PrimaryInventory", "Primary + inventory")
                + ": " + T("OrderedWork.Equipment.TagStatus."
                    + Combine(
                        LampStatus(state.PrimaryCoverage, state.FunctionActive),
                        LampStatus(state.InventoryCoverage, state.FunctionActive)),
                    Combine(
                        LampStatus(state.PrimaryCoverage, state.FunctionActive),
                        LampStatus(state.InventoryCoverage, state.FunctionActive)).ToString()));
        }

        private static void DrawLamp(Rect rect, EquipmentTagStatus status)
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
            Widgets.DrawBox(rect, 1);
            GUI.color = old;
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
