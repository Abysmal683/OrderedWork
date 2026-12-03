using System.Collections.Generic;
using RimWorld;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>
    /// Selects the best physical source for the selected Def. Search itself stays
    /// in EquipmentStockService; this layer owns source precedence and the
    /// per-operation path cache.
    /// </summary>
    internal sealed class PathCostCache
    {
        private readonly Dictionary<(int, int, int, int), float> costs =
            new Dictionary<(int, int, int, int), float>();

        internal float Cost(Pawn pawn, Thing thing)
        {
            return Cost(pawn, thing, pawn?.Position ?? IntVec3.Invalid);
        }

        internal float Cost(Pawn pawn, Thing thing, IntVec3 from)
        {
            if (thing == null)
            {
                return float.MaxValue;
            }
            (int, int, int, int) key = (thing.thingIDNumber, from.x, from.y, from.z);
            if (!costs.TryGetValue(key, out float cost))
            {
                cost = EquipmentStockService.PathCost(pawn, thing, from);
                costs[key] = cost;
            }
            return cost;
        }
    }

    internal static class EquipmentCandidateSelector
    {
        internal static Apparel? Best(Apparel? inventory, Apparel? ground)
        {
            if (inventory == null) return ground;
            if (ground == null) return inventory;
            return ApparelComparer.Compare(ground, inventory) > 0 ? ground : inventory;
        }

        internal static Apparel? FindBestApparel(Pawn pawn, string defName,
            ISet<int>? excluded, int? searchRadiusOverride, bool wholeMap,
            PathCostCache cache)
        {
            Apparel? inventory = EquipmentStockService.FindInventoryApparel(
                pawn, defName, excluded);
            Apparel? ground = EquipmentStockService.FindAvailableApparel(
                pawn, defName, searchRadiusOverride, wholeMap, cache);
            return Best(inventory, ground);
        }
    }
}
