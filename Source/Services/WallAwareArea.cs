using System.Collections.Generic;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>
    /// Matches the orbital trade beacon area: traverse passable regions, stop at
    /// door regions, and keep cells inside the radius. No Room instance is stored.
    /// </summary>
    internal readonly struct AreaCenter
    {
        internal AreaCenter(IntVec3 cell, int radius)
        {
            Cell = cell;
            Radius = radius;
        }

        internal IntVec3 Cell { get; }
        internal int Radius { get; }
    }

    internal static class WallAwareArea
    {
        internal static HashSet<IntVec3> Build(Map map,
            IReadOnlyList<IntVec3> centers, int radius)
        {
            List<AreaCenter> points = new List<AreaCenter>(centers?.Count ?? 0);
            if (centers != null)
            {
                foreach (IntVec3 center in centers)
                {
                    points.Add(new AreaCenter(center, radius));
                }
            }
            return Build(map, points);
        }

        internal static HashSet<IntVec3> Build(Map map,
            IReadOnlyList<AreaCenter> centers)
        {
            HashSet<IntVec3> cells = new HashSet<IntVec3>();
            if (map == null || centers == null || centers.Count == 0)
            {
                return cells;
            }
            foreach (AreaCenter center in centers)
            {
                Region? root = center.Cell.GetRegion(map, RegionType.Set_Passable);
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
                            if (cell.InHorDistOf(center.Cell, center.Radius))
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
