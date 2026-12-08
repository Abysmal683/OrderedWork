using System;
using System.Collections.Generic;
using OrderedWork.Data;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>
    /// B6.1 automatic search origin: one local area around the pawn.
    /// Explicit B6.2 anchors will extend this model later.
    /// </summary>
    internal sealed class EquipmentSearchOrigin
    {
        public IntVec3 PawnCenter { get; }
        public IntVec3 TargetCenter { get; }
        public IReadOnlyList<IntVec3> Centers { get; }
        public int Radius { get; }
        public bool WholeMap { get; }
        private readonly HashSet<IntVec3>? areaCells;

        private EquipmentSearchOrigin(Map map, IntVec3 pawnCenter, IntVec3 targetCenter,
            int radius, bool wholeMap)
        {
            PawnCenter = pawnCenter;
            TargetCenter = targetCenter;
            Radius = Math.Max(1, radius);
            WholeMap = wholeMap;
            Centers = pawnCenter == targetCenter
                ? new[] { pawnCenter }
                : new[] { pawnCenter, targetCenter };
            areaCells = wholeMap ? null : BuildAreaCells(map, Centers, Radius);
        }

        internal bool Contains(IntVec3 cell)
        {
            return areaCells == null || areaCells.Contains(cell);
        }

        internal static EquipmentSearchOrigin? FromCenter(Pawn pawn, IntVec3 center,
            int? searchRadiusOverride, bool wholeMap)
        {
            if (pawn?.Map == null)
            {
                return null;
            }
            int radius = searchRadiusOverride
                ?? OrderedWorkMod.Settings?.equipmentSearchRadius ?? 30;
            return Record(pawn, pawn.Position, center, radius, wholeMap);
        }

        internal static EquipmentSearchOrigin? FromJob(Pawn pawn, Job? sourceJob,
            int? searchRadiusOverride, bool wholeMap)
        {
            if (pawn?.Map == null)
            {
                return null;
            }
            IntVec3 center = WorkCenterFor(pawn, sourceJob);
            int radius = searchRadiusOverride
                ?? OrderedWorkMod.Settings?.equipmentSearchRadius ?? 30;
            return Record(pawn, pawn.Position, center, radius, wholeMap);
        }

        private static EquipmentSearchOrigin Record(Pawn pawn, IntVec3 pawnCenter,
            IntVec3 targetCenter, int radius, bool wholeMap)
        {
            EquipmentSearchOrigin origin = new EquipmentSearchOrigin(pawn.Map,
                pawnCenter, targetCenter, radius, wholeMap);
            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            if (entry != null)
            {
                entry.equipmentDebugCenter = pawnCenter;
                entry.equipmentDebugSecondCenter = targetCenter;
                entry.equipmentDebugRadius = radius;
                entry.equipmentDebugValid = true;
                entry.equipmentDebugSecondValid = pawnCenter != targetCenter;
            }
            return origin;
        }

        private static HashSet<IntVec3> BuildAreaCells(Map map,
            IReadOnlyList<IntVec3> centers, int radius)
        {
            HashSet<IntVec3> cells = new HashSet<IntVec3>();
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

        private static IntVec3 WorkCenterFor(Pawn pawn, Job? job)
        {
            Thing? targetA = job?.targetA.Thing;
            Thing? targetB = job?.targetB.Thing;
            if (targetB is Building buildingB && buildingB.InteractionCell.IsValid)
            {
                return buildingB.InteractionCell;
            }
            if (targetA is Building buildingA && buildingA.InteractionCell.IsValid)
            {
                return buildingA.InteractionCell;
            }
            if (targetA is Pawn || targetB is Pawn)
            {
                return pawn.Position;
            }
            if (targetB != null && targetB.Spawned)
            {
                return targetB.Position;
            }
            if (targetA != null && targetA.Spawned)
            {
                return targetA.Position;
            }
            if (job?.targetA.Cell.IsValid == true)
            {
                return job.targetA.Cell;
            }
            if (job?.targetB.Cell.IsValid == true)
            {
                return job.targetB.Cell;
            }
            return pawn.Position;
        }
    }
}