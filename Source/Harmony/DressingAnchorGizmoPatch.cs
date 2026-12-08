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
            result.Add(new Command_Toggle
            {
                defaultLabel = active
                    ? OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorOn",
                        "Dressing anchor (active)")
                    : OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorOff",
                        "Dressing anchor (inactive)"),
                defaultDesc = Description(building),
                icon = TexButton.Info,
                isActive = () => DressingAnchorService.IsAnchor(building),
                toggleAction = delegate { DressingAnchorService.Toggle(building); }
            });
            return result;
        }

        private static string Description(Thing anchor)
        {
            int radius = OrderedWorkMod.Settings?.equipmentSearchRadius ?? 30;
            string text = OrderedWorkText.T(
                    "OrderedWork.Equipment.DressingAnchorTip",
                    "Use this storage as the preferred place to dress and leave work clothing.")
                + "\n\n"
                + string.Format(
                    OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorRadius",
                        "Search radius: {0}"),
                    radius)
                + "\n"
                + string.Format(
                    OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorWorkTypes",
                        "WorkTypes: {0}"),
                    DressingAnchorService.WorkTypeSummary(anchor))
                + "\n"
                + OrderedWorkText.T(
                    "OrderedWork.Equipment.DressingAnchorArea",
                    "Area: orbital trade beacon model. Walls and closed doors block the search.");

            List<Thing> overlaps = DressingAnchorService.FindOverlappingAnchors()
                .Where(value => value != anchor)
                .ToList();
            if (overlaps.Count > 0)
            {
                text += "\n\n" + string.Format(
                    OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorOverlaps",
                        "Overlaps with: {0}"),
                    string.Join(", ", overlaps.Select(value => value.LabelCap)));
            }
            return text;
        }
    }
}