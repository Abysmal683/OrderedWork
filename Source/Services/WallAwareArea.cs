using System.Collections.Generic;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>
    /// Matches the orbital trade beacon area: traverse passable regions, stop at
    /// door regions, and keep cells inside the radius. No Room instance is stored.
    /// </summary>
    internal static class WallAwareArea
    {
        internal static HashSet<IntVec3> Build(Map map,
            IReadOnlyList<IntVec3> centers, int radius)
        {
            HashSet<IntVec3> cells = new HashSet<IntVec3>();
            if (map == null || centers == null || centers.Count == 0)
            {
                return cells;
            }
            foreach (IntVec3 center in centers)
            {
                Region? root = center.GetRegion(map, RegionType.Set_Passable);
                if (root == null)
                {
                    continue;
                }
                RegionTraverser.BreadthFirstTraverse(root,
                    (from, region) => !region.IsDoorway,
                    region =>
                    {
                        foreach (IntVec3 cell in region.Cells)
                        {
                            if (cell.InHorDistOf(center, radius))
                            {
                                cells.Add(cell);
                            }
                        }
                        return false;
                    },
                    256,
                    RegionType.Set_Passable);
            }
            return cells;
        }
    }
}
