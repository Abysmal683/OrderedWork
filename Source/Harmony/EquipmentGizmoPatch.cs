using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI;
using RimWorld;
using UnityEngine;
using OrderedWork.UI.Layout;
using Verse;

namespace OrderedWork.Harmony
{
    [HarmonyLib.HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    internal static class EquipmentGizmoPatch
    {
        private sealed class EquipmentCommand : Command_Action
        {
            public Func<IEnumerable<FloatMenuOption>>? MenuFactory;

            public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions =>
                MenuFactory?.Invoke() ?? Enumerable.Empty<FloatMenuOption>();
        }

        [HarmonyLib.HarmonyPostfix]
        private static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            List<Gizmo> result = __result != null ? __result.ToList() : new List<Gizmo>();
            if (__instance == null || !__instance.IsColonistPlayerControlled || __instance.Downed
                || OrderedWorkMod.Settings == null || !OrderedWorkMod.Settings.equipmentEnabled)
            {
                return result;
            }

            if (Find.Selector.SelectedPawns.Count == 0 || Find.Selector.SelectedPawns[0] != __instance)
            {
                return result;
            }

            if (EquipmentDressTracker.HasCancelable(__instance))
            {
                result.Add(new Command_Action
                {
                    defaultLabel = OrderedWorkText.T("OrderedWork.Equipment.CancelGizmo",
                        "Cancel equipment"),
                    defaultDesc = OrderedWorkText.T("OrderedWork.Equipment.CancelGizmoTip",
                        "Cancel equipment jobs and player-forced jobs."),
                    icon = TexButton.CloseXSmall,
                    action = delegate { EquipmentJobScheduler.CancelManualAndForced(__instance); }
                });
            }

            result.Add(new EquipmentCommand
            {
                defaultLabel = OrderedWorkText.T("OrderedWork.Equipment.Gizmo", "Equipment"),
                defaultDesc = OrderedWorkText.T("OrderedWork.Equipment.GizmoTip",
                    "Equip now; right-click for radius/whole map or open the pawn equipment tab."),
                icon = EquipmentGizmoIcon(),
                onHover = delegate
                {
                    bool area = OrderedWorkMod.Settings?.equipmentSearchAreaEnabled ?? true;
                    PreviewSticky = false;
                    PreviewRadius = area ? DefaultRadius() : 0f;
                    PreviewExpireFrame = Time.frameCount + 2;
                },
                action = delegate
                {
                    bool area = OrderedWorkMod.Settings?.equipmentSearchAreaEnabled ?? true;
                    Run(__instance, area ? DefaultRadius() : null, !area, UiKeyBindings.QueueOrder);
                },
                MenuFactory = delegate { return BuildMenu(__instance); }
            });
            return result;
        }

        private static Texture2D? equipmentGizmoIcon;

        private static Texture2D EquipmentGizmoIcon()
        {
            if (equipmentGizmoIcon == null)
            {
                equipmentGizmoIcon = ContentFinder<Texture2D>.Get(
                    "UI/Gizmos/equipment_gizmo", false) ?? TexButton.Info;
            }
            return equipmentGizmoIcon;
        }

        internal static IntVec3 PreviewCenter;
        internal static float PreviewRadius = -1f;
        internal static bool PreviewSticky;
        internal static int PreviewExpireFrame;

        internal static int DefaultRadius()
        {
            return Mathf.Max(1, OrderedWorkMod.Settings?.equipmentSearchRadius ?? 30);
        }

        private static List<FloatMenuOption> BuildMenu(Pawn source)
        {
            int radius = DefaultRadius();
            int plus50 = Mathf.CeilToInt(radius * 1.5f);
            int plus100 = radius * 2;
            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                WithPreview(new FloatMenuOption(
                    string.Format(OrderedWorkText.T("OrderedWork.Equipment.GizmoCurrent",
                        "Equip now · radius {0}"), radius),
                    delegate { Run(source, radius, false); }), source, radius),
                WithPreview(new FloatMenuOption(
                    string.Format(OrderedWorkText.T("OrderedWork.Equipment.GizmoRadius50",
                        "Equip now · radius +50% ({0})"), plus50),
                    delegate { Run(source, plus50, false); }), source, plus50),
                WithPreview(new FloatMenuOption(
                    string.Format(OrderedWorkText.T("OrderedWork.Equipment.GizmoRadius100",
                        "Equip now · radius +100% ({0})"), plus100),
                    delegate { Run(source, plus100, false); }), source, plus100),
                WithPreview(new FloatMenuOption(
                    OrderedWorkText.T("OrderedWork.Equipment.GizmoWholeMap",
                        "Equip now · whole map"),
                    delegate { Run(source, null, true); }), source, 0f)
                ,
                new FloatMenuOption(
                    OrderedWorkText.T("OrderedWork.Equipment.GizmoOpen",
                        "Open equipment tab"),
                    delegate { Dialog_WorkControlDetails.OpenEquipment(source); })
            };
            return options;
        }
        private static FloatMenuOption WithPreview(FloatMenuOption option,
            Pawn source, float radius)
        {
            option.mouseoverGuiAction = _ =>
            {
                PreviewSticky = true;
                PreviewRadius = radius;
            };
            return option;
        }
        private static void Run(Pawn source, int? radius, bool wholeMap, bool queue = false)
        {
            List<Pawn> pawns = Find.Selector.SelectedPawns
                .Where(value => value != null && value.IsColonistPlayerControlled && !value.Downed)
                .ToList();
            if (pawns.Count == 0)
            {
                pawns.Add(source);
            }

            List<EquipmentSet> sets = EquipmentSetStore.LoadCached();
            int unable = 0;
            foreach (Pawn pawn in pawns)
            {
                PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
                if (!EquipmentActionAvailability.HasAssignedSet(pawn, entry))
                {
                    // No assignment: leave vanilla outfit/equipment behavior untouched.
                    continue;
                }

                EquipmentCatalogSnapshot catalog = EquipmentCatalogBuilder.Build(pawn);
                if (EquipmentExecutionService.EquipNow(pawn, entry, catalog, sets, radius, wholeMap, queue) <= 0)
                {
                    unable++;
                }
            }

            if (unable > 0)
            {
                Messages.Message(
                    string.Format(OrderedWorkText.T("OrderedWork.Equipment.GizmoNothing",
                        "No equipment jobs queued for {0} selected pawn(s): already equipped, no plan, or no reachable/available stock."), unable),
                    MessageTypeDefOf.RejectInput,
                    false);
            }
        }
    }
}
