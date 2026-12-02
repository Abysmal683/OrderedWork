using OrderedWork.Core;
using OrderedWork.Localization;
using OrderedWork.UI.Layout;
using UnityEngine;

namespace OrderedWork.UI
{
    /// <summary>Presentation-only mapping for the tag status used by set rows.</summary>
    public static class EquipmentTagStatusView
    {
        public static string Label(EquipmentTagState? state)
        {
            if (state == null)
            {
                return "";
            }
            switch (state.Status)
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
            return state.Status switch
            {
                EquipmentTagStatus.Complete => UiColors.SelectionGreen,
                EquipmentTagStatus.Contributing => UiColors.WarningText,
                EquipmentTagStatus.Pending => UiColors.CompareBlue,
                EquipmentTagStatus.Paused => UiColors.CompareBlue,
                _ => null
            };
        }
    }
}
