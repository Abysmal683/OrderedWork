using System;
using OrderedWork.Data;
using Verse;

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

        internal static EquipmentSearchOrigin? FromJob(Pawn pawn,
            int? searchRadiusOverride, bool wholeMap)
        {
            if (pawn?.Map == null)
            {
                return null;
            }
            IntVec3 center = pawn.Position;
            int radius = searchRadiusOverride
                ?? OrderedWorkMod.Settings?.equipmentSearchRadius ?? 30;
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
    }
}