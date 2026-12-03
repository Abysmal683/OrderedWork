using HarmonyLib;
using OrderedWork.Services;
using Verse;

namespace OrderedWork.Harmony
{
    [HarmonyPatch(typeof(Pawn), "Tick")]
    internal static class EquipmentAutonomyPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn __instance)
        {
            EquipmentAutonomyService.Tick(__instance);
        }
    }
}
