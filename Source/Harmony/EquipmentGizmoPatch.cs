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

            result.Add(new EquipmentCommand
            {
                defaultLabel = OrderedWorkText.T("OrderedWork.Equipment.Gizmo", "Equipment"),
                defaultDesc = OrderedWorkText.T("OrderedWork.Equipment.GizmoTip",
                    "Open the equipment panel. Right-click to equip now or edit sets."),
                icon = TexButton.Info,
                action = delegate { Dialog_WorkControlDetails.OpenEquipment(__instance); },
                MenuFactory = delegate { return BuildMenu(__instance); }
            });
            return result;
        }

        private static List<FloatMenuOption> BuildMenu(Pawn source)
        {
            int radius = OrderedWorkMod.Settings?.equipmentSearchRadius ?? 30;
            return new List<FloatMenuOption>
            {
                new FloatMenuOption(
                    string.Format(OrderedWorkText.T("OrderedWork.Equipment.GizmoCurrent", "Equip now · radius {0}"), radius),
                    delegate { Run(source, null, false); }),
                new FloatMenuOption(
                    string.Format(OrderedWorkText.T("OrderedWork.Equipment.GizmoRadius", "Equip now · radius {0}"), 100),
                    delegate { Run(source, 100, false); }),
                new FloatMenuOption(
                    string.Format(OrderedWorkText.T("OrderedWork.Equipment.GizmoRadius", "Equip now · radius {0}"), 200),
                    delegate { Run(source, 200, false); }),
                new FloatMenuOption(
                    OrderedWorkText.T("OrderedWork.Equipment.GizmoWholeMap", "Equip now · whole map"),
                    delegate { Run(source, null, true); }),
                new FloatMenuOption(
                    OrderedWorkText.T("OrderedWork.Equipment.GizmoOpen", "Open equipment panel"),
                    delegate { Dialog_WorkControlDetails.OpenEquipment(source); }),
                new FloatMenuOption(
                    OrderedWorkText.T("OrderedWork.Equipment.GizmoSets", "Edit equipment sets"),
                    delegate { Find.WindowStack.Add(new Dialog_EquipmentEditor(LoadedModManager.GetMod<OrderedWorkMod>())); })
            };
        }

        private static void Run(Pawn source, int? radius, bool wholeMap)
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
                if (!HasAssignedSet(pawn, entry))
                {
                    // No assignment: leave vanilla outfit/equipment behavior untouched.
                    continue;
                }

                EquipmentCatalogSnapshot catalog = EquipmentCatalogBuilder.Build(pawn);
                if (EquipmentExecutionService.EquipNow(pawn, entry, catalog, sets, radius, wholeMap) <= 0)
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

        private static bool HasAssignedSet(Pawn pawn, PawnWorkOrder? entry)
        {
            if (entry != null
                && (entry.mandatoryEquipmentSetIds.Count > 0
                    || entry.emergencyEquipmentSetIds.Count > 0
                    || entry.principalEquipmentSetIds.Count > 0))
            {
                return true;
            }

            WorkTypeDef? activeWork = ActiveWorkService.GetActiveWorkType(pawn);
            WorkConfigProfile? profile = WorkConfigStore.LoadCachedActive().Profile;
            return activeWork != null
                && profile != null
                && profile.WorkTypes.TryGetValue(activeWork.defName, out WorkTypeConfig? config)
                && config != null
                && !string.IsNullOrWhiteSpace(config.EquipmentSetId);
        }
    }
}
