using System;
using OrderedWork.Core;
using OrderedWork.Data;

namespace OrderedWork.Services
{
    /// <summary>
    /// Single translation from persisted pawn overrides to the pure resolver model.
    /// UI badges and execution must use this path so they cannot diverge.
    /// </summary>
    internal static class EquipmentOverridesMapper
    {
        public static EquipmentOverrides Build(PawnWorkOrder? entry)
        {
            EquipmentOverrides result = new EquipmentOverrides();
            if (entry?.equipmentOverrides == null)
            {
                return result;
            }

            foreach (PawnEquipmentOverride value in entry.equipmentOverrides)
            {
                if (value == null)
                {
                    continue;
                }

                string kind = (value.kind ?? "").Trim();
                string defName = (value.defName ?? "").Trim();
                string bodyDefName = (value.bodyDefName ?? "").Trim();
                string bodyPartGroupDefName = (value.bodyPartGroupDefName ?? "").Trim();
                string apparelLayerDefName = (value.apparelLayerDefName ?? "").Trim();
                if (!EquipmentAssignmentRules.IsValidOverride(
                    kind,
                    bodyDefName,
                    bodyPartGroupDefName,
                    apparelLayerDefName,
                    defName))
                {
                    continue;
                }

                switch (kind)
                {
                    case "forced_apparel":
                        result.ForcedApparel[new ApparelSlotKey(
                            bodyDefName,
                            bodyPartGroupDefName,
                            apparelLayerDefName)] = defName;
                        break;
                    case "primary_equipment":
                        result.PrimaryEquipmentDefName = defName;
                        break;
                    case "inventory":
                        if (value.forbidden)
                        {
                            result.ForbiddenInventory.Add(defName);
                            break;
                        }
                        result.Inventory[defName] = value.count;
                        result.InventoryModes[defName] = InventoryRetentionMode.Fixed;
                        break;
                }
            }

            return result;
        }
    }
}
