using System;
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
        public IntVec3 Center { get; }
        public int Radius { get; }
        public bool WholeMap { get; }

        private EquipmentSearchOrigin(IntVec3 center, int radius, bool wholeMap)
        {
            Center = center;
            Radius = Math.Max(1, radius);
            WholeMap = wholeMap;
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
            return Record(pawn, center, radius, wholeMap);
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
            return Record(pawn, center, radius, wholeMap);
        }

        private static EquipmentSearchOrigin Record(Pawn pawn, IntVec3 center,
            int radius, bool wholeMap)
        {
            EquipmentSearchOrigin origin = new EquipmentSearchOrigin(center, radius,
                wholeMap);
            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            if (entry != null)
            {
                entry.equipmentDebugCenter = center;
                entry.equipmentDebugRadius = radius;
                entry.equipmentDebugValid = true;
            }
            return origin;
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