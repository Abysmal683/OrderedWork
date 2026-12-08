using System;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Data;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>
    /// Automatic B6 search origin. The work anchor comes from the job target;
    /// the dressing anchor is the nearest player storage inside the first radius.
    /// </summary>
    internal sealed class EquipmentSearchOrigin
    {
        public IntVec3 WorkCenter { get; }
        public IntVec3 ApparelCenter { get; }
        public int WorkRadius { get; }
        public int DressingRadius { get; }
        public bool WholeMap { get; }

        private EquipmentSearchOrigin(IntVec3 workCenter, IntVec3 apparelCenter,
            int workRadius, int dressingRadius, bool wholeMap)
        {
            WorkCenter = workCenter;
            ApparelCenter = apparelCenter;
            WorkRadius = Math.Max(1, workRadius);
            DressingRadius = Math.Max(1, dressingRadius);
            WholeMap = wholeMap;
        }

        internal static EquipmentSearchOrigin? FromJob(Pawn pawn, Job? sourceJob,
            int? searchRadiusOverride, bool wholeMap)
        {
            if (pawn?.Map == null)
            {
                return null;
            }
            IntVec3 workCenter = WorkCenterFor(pawn, sourceJob);
            int workRadius = searchRadiusOverride
                ?? OrderedWorkMod.Settings?.equipmentSearchRadius ?? 30;
            int dressingRadius = searchRadiusOverride
                ?? OrderedWorkMod.Settings?.equipmentDressingRadius ?? 30;
            Thing? storage = FindStorage(pawn, workCenter, workRadius, wholeMap);
            IntVec3 apparelCenter = storage != null
                ? (storage.InteractionCell.IsValid ? storage.InteractionCell : storage.Position)
                : workCenter;
            EquipmentSearchOrigin origin = new EquipmentSearchOrigin(workCenter,
                apparelCenter, workRadius, dressingRadius, wholeMap);
            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            if (entry != null)
            {
                entry.equipmentDebugWorkCenter = workCenter;
                entry.equipmentDebugApparelCenter = apparelCenter;
                entry.equipmentDebugWorkRadius = workRadius;
                entry.equipmentDebugDressingRadius = dressingRadius;
                entry.equipmentDebugValid = true;
            }
            return origin;
        }

        private static IntVec3 WorkCenterFor(Pawn pawn, Job? job)
        {
            Thing? targetA = job?.targetA.Thing;
            Thing? targetB = job?.targetB.Thing;
            // B6 stations can be on either target. Animal harvesting spots use
            // targetB while targetA is the animal, so check both before moving targets.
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

        private static Thing? FindStorage(Pawn pawn, IntVec3 center, int radius,
            bool wholeMap)
        {
            PathCostCache costs = new PathCostCache();
            return pawn.Map.listerBuildings.allBuildingsColonist
                .Where(building => building != null && building.Spawned)
                .Where(building => building is Building_Storage
                    || building is Building_OutfitStand
                    || building is Building_Bookcase)
                .Where(building => wholeMap
                    || building.Position.DistanceTo(center) <= radius)
                .Where(building => pawn.CanReach(building,
                    PathEndMode.ClosestTouch, Danger.Deadly))
                .OrderBy(building => costs.Cost(pawn, building))
                .FirstOrDefault();
        }
    }
}