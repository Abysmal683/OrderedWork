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
            areaCells = wholeMap ? null : WallAwareArea.Build(map, Centers, Radius);
        }

        private EquipmentSearchOrigin(Map map, IReadOnlyList<IntVec3> centers,
            IReadOnlyList<int> radii, IntVec3 pawnCenter, IntVec3 targetCenter,
            bool wholeMap)
        {
            PawnCenter = pawnCenter;
            TargetCenter = targetCenter;
            Centers = centers;
            Radius = radii.Count > 0 ? Math.Max(1, radii[0]) : 1;
            WholeMap = wholeMap;
            if (wholeMap)
            {
                areaCells = null;
                return;
            }
            List<AreaCenter> points =
                new List<AreaCenter>(centers.Count);
            for (int i = 0; i < centers.Count; i++)
            {
                int radius = i < radii.Count
                    ? Math.Max(1, radii[i])
                    : Radius;
                points.Add(new AreaCenter(centers[i], radius));
            }
            areaCells = WallAwareArea.Build(map, points);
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
                ?? OrderedWorkMod.Settings?.equipmentSearchRadius
                ?? OrderedWorkSettings.DefaultEquipmentSearchRadius;
            return Record(pawn, pawn.Position, center, radius, wholeMap);
        }

        internal static EquipmentSearchOrigin? FromAnchors(Pawn pawn,
            IReadOnlyList<Thing> anchors, int? searchRadiusOverride, bool wholeMap)
        {
            if (pawn?.Map == null || anchors == null || anchors.Count == 0)
            {
                return null;
            }
            int pawnRadius = searchRadiusOverride
                ?? OrderedWorkMod.Settings?.equipmentSearchRadius
                ?? OrderedWorkSettings.DefaultEquipmentSearchRadius;
            List<IntVec3> centers = new List<IntVec3>(anchors.Count + 1)
            {
                pawn.Position
            };
            List<int> radii = new List<int>(anchors.Count + 1)
            {
                Math.Max(1, pawnRadius)
            };
            foreach (Thing anchor in anchors)
            {
                if (anchor?.Spawned != true)
                {
                    continue;
                }
                centers.Add(anchor.InteractionCell.IsValid
                    ? anchor.InteractionCell
                    : anchor.Position);
                radii.Add(searchRadiusOverride
                    ?? DressingAnchorService.RadiusFor(anchor));
            }
            IntVec3 target = centers.Count > 1 ? centers[1] : pawn.Position;
            EquipmentSearchOrigin origin = new EquipmentSearchOrigin(pawn.Map,
                centers, radii, pawn.Position, target, wholeMap);
            List<AreaCenter> debugAreas = new List<AreaCenter>(centers.Count);
            for (int i = 0; i < centers.Count; i++)
            {
                debugAreas.Add(new AreaCenter(centers[i], radii[i]));
            }
            EquipmentSearchDebug.Set(pawn, debugAreas);
            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            if (entry != null)
            {
                entry.equipmentDebugCenter = pawn.Position;
                entry.equipmentDebugSecondCenter = target;
                entry.equipmentDebugRadius = Math.Max(1, pawnRadius);
                entry.equipmentDebugValid = true;
                entry.equipmentDebugSecondValid = target != pawn.Position;
            }
            return origin;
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
                ?? OrderedWorkMod.Settings?.equipmentSearchRadius
                ?? OrderedWorkSettings.DefaultEquipmentSearchRadius;
            return Record(pawn, pawn.Position, center, radius, wholeMap);
        }

        private static EquipmentSearchOrigin Record(Pawn pawn, IntVec3 pawnCenter,
            IntVec3 targetCenter, int radius, bool wholeMap)
        {
            EquipmentSearchOrigin origin = new EquipmentSearchOrigin(pawn.Map,
                pawnCenter, targetCenter, radius, wholeMap);
            List<AreaCenter> debugAreas = new List<AreaCenter>
            {
                new AreaCenter(pawnCenter, radius)
            };
            if (targetCenter != pawnCenter)
            {
                debugAreas.Add(new AreaCenter(targetCenter, radius));
            }
            EquipmentSearchDebug.Set(pawn, debugAreas);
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

        internal static IntVec3 WorkCenterFor(Pawn pawn, Job? job)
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