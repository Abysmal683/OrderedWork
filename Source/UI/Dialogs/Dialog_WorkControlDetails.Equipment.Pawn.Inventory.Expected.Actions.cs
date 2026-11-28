using System;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Data;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
        private PawnEquipmentOverride? FindInventoryOverride(PawnWorkOrder entry,
            string defName)
        {
            return entry.equipmentOverrides.FirstOrDefault(value => value != null
                && value.kind == "inventory"
                && string.Equals(value.defName, defName, StringComparison.Ordinal));
        }

        private PawnEquipmentOverride GetOrCreateInventoryOverride(PawnWorkOrder entry,
            string defName, int initialCount, InventoryRetentionMode mode)
        {
            PawnEquipmentOverride? value = FindInventoryOverride(entry, defName);
            if (value != null)
            {
                return value;
            }
            value = new PawnEquipmentOverride
            {
                kind = "inventory",
                defName = defName,
                count = initialCount,
                mode = mode
            };
            entry.equipmentOverrides.Add(value);
            return value;
        }

        private void AddInventoryOverride(PawnWorkOrder entry, string defName)
        {
            PawnEquipmentOverride? value = FindInventoryOverride(entry, defName);
            if (value == null)
            {
                value = GetOrCreateInventoryOverride(
                    entry, defName, 1, InventoryRetentionMode.Dynamic);
            }
            else
            {
                value.count++;
                value.forbidden = false;
            }
            TouchEquipmentOverrides(entry);
        }

        private void AdjustInventoryOverride(PawnWorkOrder entry, string defName, int delta)
        {
            PawnEquipmentOverride? value = FindInventoryOverride(entry, defName);
            if (value == null)
            {
                value = GetOrCreateInventoryOverride(
                    entry, defName, delta, InventoryRetentionMode.Dynamic);
            }
            else
            {
                value.count += delta;
                value.forbidden = false;
            }
            TouchEquipmentOverrides(entry);
        }

        private void SetInventoryMode(PawnWorkOrder entry, string defName,
            InventoryRetentionMode mode)
        {
            PawnEquipmentOverride value = GetOrCreateInventoryOverride(
                entry, defName, 0, mode);
            value.mode = mode;
            TouchEquipmentOverrides(entry);
        }

        private void RemoveInventoryOverride(PawnWorkOrder entry, string defName)
        {
            entry.equipmentOverrides.RemoveAll(value => value != null
                && value.kind == "inventory"
                && string.Equals(value.defName, defName, StringComparison.Ordinal));
            TouchEquipmentOverrides(entry);
        }

        private void PruneOrphanInventoryOverrides(PawnWorkOrder? entry,
            EquipmentEffectivePlan plan)
        {
            if (entry?.equipmentOverrides == null)
            {
                return;
            }
            int removed = entry.equipmentOverrides.RemoveAll(value => value != null
                && value.kind == "inventory"
                && value.count <= 0
                && !plan.InventoryFromSets.ContainsKey(value.defName));
            if (removed > 0)
            {
                TouchEquipmentOverrides(entry);
            }
        }

        private void TouchEquipmentOverrides(PawnWorkOrder entry)
        {
            entry.NormalizePolicy();
            entry.orderVersion++;
            equipmentPawnPlanCache = null;
            equipmentPawnPlanTick = -1;
        }
    }
}
