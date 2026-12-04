using HarmonyLib;
using OrderedWork.Data;
using OrderedWork.Services;
using RimWorld;
using Verse;

namespace OrderedWork.Harmony
{
    /// <summary>Temporary diagnostic for identifying external primary changes.</summary>
    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.AddEquipment))]
    internal static class EquipmentEquipTracePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn_EquipmentTracker __instance, ThingWithComps added)
        {
            Pawn? pawn = __instance?.pawn;
            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            string? locked = PrimaryEquipmentPolicy.LockedDefName(entry);
            if (pawn == null || added?.def == null || locked == null)
            {
                return;
            }
            Log.Message("[OrderedWork][EquipTrace] pawn=" + pawn.LabelShort
                + " added=" + added.def.defName
                + " currentJob=" + (pawn.CurJob?.def?.defName ?? "-")
                + " forced=" + (pawn.CurJob?.playerForced == true)
                + " locked=" + locked);
        }
    }
}