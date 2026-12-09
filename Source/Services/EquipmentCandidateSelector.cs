using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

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

        internal float Cost(Pawn pawn, IntVec3 cell)
        {
            if (pawn?.Map == null || !cell.IsValid) return float.MaxValue;
            if (pawn.Position == cell) return 0f;
            PawnPath path = pawn.Map.pathFinder.FindPathNow(
                pawn.Position, new LocalTargetInfo(cell), pawn, null,
                PathEndMode.ClosestTouch);
            try
            {
                return path.Found ? path.TotalCost : float.MaxValue;
            }
            finally
            {
                path.ReleaseToPool();
            }
        }
        internal float Cost(Pawn pawn, Thing thing)
        {
            return Cost(pawn, thing, pawn?.Position ?? IntVec3.Invalid);
        }

        internal float Distance(Pawn pawn, Thing thing)
        {
            if (pawn?.Map == null || thing == null) return float.MaxValue;
            PawnPath path = pawn.Map.pathFinder.FindPathNow(
                pawn.Position, new LocalTargetInfo(thing), pawn, null,
                PathEndMode.ClosestTouch);
            try
            {
                return path.Found
                    ? Math.Max(0, path.NodesReversed.Count - 1)
                    : float.MaxValue;
            }
            finally
            {
                path.ReleaseToPool();
            }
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
    }
}
