using OrderedWork.Core;
using OrderedWork.Data;

namespace OrderedWork.Services
{
    /// <summary>
    /// Removes overrides that no longer carry a set contribution and cannot add
    /// inventory. Positive custom targets survive; zero/negative orphans do not.
    /// </summary>
    internal static class EquipmentInventoryPruner
    {
        public static bool Normalize(PawnWorkOrder? entry, EquipmentPlan plan)
        {
            if (entry?.equipmentOverrides == null)
            {
                return false;
            }
            int removed = entry.equipmentOverrides.RemoveAll(value => value != null
                && value.kind == "inventory"
                && value.count <= 0
                && !string.IsNullOrEmpty(value.defName)
                && !plan.InventoryFromSets.ContainsKey(value.defName));
            if (removed > 0)
            {
                entry.orderVersion++;
            }
            return removed > 0;
        }
    }
}
