using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI;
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
                toggleAction = delegate
                {
                    bool wasActive = DressingAnchorService.IsAnchor(building);
                    DressingAnchorService.Toggle(building);
                    if (!wasActive && DressingAnchorService.IsAnchor(building))
                    {
                        Find.WindowStack.Add(new Dialog_AnchorConfig(building, true));
                    }
                },
                MenuFactory = () => BuildAnchorMenu(building)
            });
            return result;
        }

        private static IEnumerable<FloatMenuOption> BuildAnchorMenu(Thing anchor)
        {
            if (DressingAnchorService.IsAnchor(anchor))
            {
                yield return new FloatMenuOption(
                    OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorConfigure",
                        "Configure anchor..."),
                    delegate
                    {
                        Find.WindowStack.Add(new Dialog_AnchorConfig(anchor, false));
                    });
                yield return new FloatMenuOption(
                    OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorCopyPage",
                        "Copy anchor page"),
                    delegate { DressingAnchorConfigClipboard.Copy(anchor); });
            }
            else
            {
                yield return new FloatMenuOption(
                    OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorConfigure",
                        "Configure anchor..."),
                    delegate
                    {
                        DressingAnchorService.Toggle(anchor);
                        if (DressingAnchorService.IsAnchor(anchor))
                        {
                            Find.WindowStack.Add(new Dialog_AnchorConfig(anchor, true));
                        }
                    });
            }
            if (DressingAnchorConfigClipboard.HasValue)
            {
                yield return new FloatMenuOption(
                    OrderedWorkText.T(
                        "OrderedWork.Equipment.DressingAnchorPastePage",
                        "Paste anchor page"),
                    delegate
                    {
                        if (!DressingAnchorService.IsAnchor(anchor))
                        {
                            DressingAnchorService.Toggle(anchor);
                        }
                        if (!DressingAnchorConfigClipboard.TryPaste(anchor))
                        {
                            Messages.Message(OrderedWorkText.T(
                                "OrderedWork.Equipment.DressingAnchorPasteFailed",
                                "Could not paste the anchor page."),
                                MessageTypeDefOf.RejectInput, false);
                        }
                    });
            }

            List<Thing> anchors = DressingAnchorService.FindAnchors(anchor.Map);
            if (anchors.Count == 0)
            {
                yield break;
            }
            yield return new FloatMenuOption(
                OrderedWorkText.T(
                    "OrderedWork.Equipment.DressingAnchorNextActive",
                    "Next active anchor"),
                delegate { JumpToAnchor(NextAnchor(anchor)); });
            yield return new FloatMenuOption(
                OrderedWorkText.T(
                    "OrderedWork.Equipment.DressingAnchorSearch",
                    "Search anchors..."),
                delegate
                {
                    Find.WindowStack.Add(new Dialog_AnchorSearch(
                        DressingAnchorService.FindAnchors(anchor.Map),
                        JumpToAnchor));
                });
        }

        private static Thing? NextAnchor(Thing current)
        {
            List<Thing> anchors = DressingAnchorService.FindAnchors(current.Map);
            if (anchors.Count == 0)
            {
                return null;
            }
            int index = anchors.IndexOf(current);
            return anchors[(index + 1) % anchors.Count];
        }

        private static void JumpToAnchor(Thing? anchor)
        {
            if (anchor?.Map == null)
            {
                return;
            }
            Find.Selector.ClearSelection();
            Find.Selector.Select(anchor, true, false);
            CameraJumper.TryJump(anchor.Position, anchor.Map);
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
                        "OrderedWork.Equipment.DressingAnchorGroup",
                        "Group: {0}"),
                    DressingAnchorService.AnchorGroupLabel(anchor))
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