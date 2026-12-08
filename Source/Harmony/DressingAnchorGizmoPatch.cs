using System.Collections.Generic;
using System.Linq;
using OrderedWork.Localization;
using OrderedWork.Services;
using RimWorld;
using Verse;

namespace OrderedWork.Harmony
{
    [HarmonyLib.HarmonyPatch(typeof(Thing), nameof(Thing.GetGizmos))]
    internal static class DressingAnchorGizmoPatch
    {
        [HarmonyLib.HarmonyPostfix]
        private static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result,
            Thing __instance)
        {
            List<Gizmo> result = __result != null ? __result.ToList() : new List<Gizmo>();
            if (!(__instance is Building building) || !building.Spawned
                || building.Faction != Faction.OfPlayer
                || !DressingAnchorService.IsEligible(building))
            {
                return result;
            }
            bool active = DressingAnchorService.IsAnchor(building);
            result.Add(new Command_Action
            {
                defaultLabel = OrderedWorkText.T(
                    "OrderedWork.Equipment.DressingAnchor", "Dressing anchor"),
                defaultDesc = OrderedWorkText.T(
                    "OrderedWork.Equipment.DressingAnchorTip",
                    "Use this storage as the preferred place to dress and leave work clothing."),
                icon = TexButton.Info,
                action = delegate { DressingAnchorService.Toggle(building); }
            });
            return result;
        }
    }
}