using System;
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
        private sealed class AnchorCommand : Command_Toggle
        {
            public Func<IEnumerable<FloatMenuOption>>? MenuFactory;

            public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions =>
                MenuFactory?.Invoke() ?? Enumerable.Empty<FloatMenuOption>();
        }

        private static readonly int[] RadiusOptions = { 8, 12, 16, 20, 24, 30, 40 };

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
            result.Add(new AnchorCommand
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
                toggleAction = delegate { DressingAnchorService.Toggle(building); },
                MenuFactory = active
                    ? () => BuildRadiusMenu(building)
                    : null
            });
            return result;
        }

        private static IEnumerable<FloatMenuOption> BuildRadiusMenu(Thing anchor)
        {
            int defaultRadius = OrderedWorkMod.Settings?.equipmentSearchRadius
                ?? OrderedWorkSettings.DefaultEquipmentSearchRadius;
            yield return new FloatMenuOption(
                string.Format(
                    OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorUseDefaultRadius",
                        "Use default radius ({0})"),
                    defaultRadius),
                delegate { DressingAnchorService.SetRadius(anchor, 0); });
            foreach (int radius in RadiusOptions)
            {
                yield return new FloatMenuOption(
                    string.Format(
                        OrderedWorkText.T(
                            "OrderedWork.Equipment.DressingAnchorRadiusOption",
                            "Radius: {0}"),
                        radius),
                    delegate { DressingAnchorService.SetRadius(anchor, radius); });
            }
        }

        private static string Description(Thing anchor)
        {
            int radius = DressingAnchorService.RadiusFor(anchor);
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