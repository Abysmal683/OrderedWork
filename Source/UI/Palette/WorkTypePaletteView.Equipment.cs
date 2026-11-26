using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Config;
using OrderedWork.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    internal static partial class WorkTypePaletteView
    {
        private static Texture2D? equipmentIcon;

        internal static Texture2D? EquipmentIcon()
        {
            if (equipmentIcon != null)
            {
                return equipmentIcon;
            }

            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_Duster")
                ?? DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_TribalA")
                ?? DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_Pants");
            equipmentIcon = def?.uiIcon;
            return equipmentIcon;
        }

        private static void OpenWorkTypeEquipmentMenu(WorkTypeDef type)
        {
            if (type == null)
            {
                return;
            }

            OrderedWorkMod? host = LoadedModManager.GetMod<OrderedWorkMod>();
            if (host == null)
            {
                return;
            }

            EquipmentSet? assigned = GetWorkTypeSet(type);
            string assign = OrderedWork.Localization.OrderedWorkText.T(
                assigned != null
                    ? "OrderedWork.Palette.EquipmentReassign"
                    : "OrderedWork.Palette.EquipmentAssign",
                assigned != null ? "Reassign equipment set..." : "Assign equipment set...");
            string create = OrderedWork.Localization.OrderedWorkText.T(
                "OrderedWork.Palette.EquipmentCreate", "Create equipment set...");
            string open = OrderedWork.Localization.OrderedWorkText.T(
                "OrderedWork.Palette.EquipmentOpen", "Open editor");

            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                new FloatMenuOption(assign, delegate { OpenAssignMenu(host, type, assigned != null); })
            };

            if (assigned != null)
            {
                options.Add(new FloatMenuOption(
                    OrderedWork.Localization.OrderedWorkText.T(
                        "OrderedWork.Palette.EquipmentUnassign", "Unassign equipment set"),
                    delegate
                    {
                        host.AssignWorkTypeEquipmentSet(type, "");
                        Messages.Message(
                            OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Palette.EquipmentUnassigned", "Equipment set unassigned."),
                            MessageTypeDefOf.TaskCompletion,
                            false);
                    }));
            }

            options.Add(new FloatMenuOption(create, delegate { host.CreateWorkTypeEquipmentSet(type); }));
            options.Add(new FloatMenuOption(open, delegate { OpenEditor(host, assigned); }));

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void OpenAssignMenu(OrderedWorkMod host, WorkTypeDef type, bool reassign)
        {
            EquipmentSet? assigned = GetWorkTypeSet(type);
            List<EquipmentSet> candidates = EquipmentSetStore.LoadCached()
                .Where(set => set != null)
                .Where(set => !reassign || assigned == null
                    || !string.Equals(set.Id, assigned.Id, StringComparison.Ordinal))
                .OrderBy(set => set.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (EquipmentSet set in candidates)
            {
                EquipmentSet captured = set;
                options.Add(new FloatMenuOption(captured.Name, delegate
                {
                    host.AssignWorkTypeEquipmentSet(type, captured.Id);
                    Messages.Message(
                        OrderedWork.Localization.OrderedWorkText.T("OrderedWork.Palette.EquipmentAssigned", "Equipment set assigned."),
                        MessageTypeDefOf.TaskCompletion,
                        false);
                }));
            }

            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption(
                    OrderedWork.Localization.OrderedWorkText.T(
                        "OrderedWork.Palette.EquipmentNone",
                        reassign ? "No other WorkType equipment sets." : "No WorkType equipment sets."),
                    null));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static EquipmentSet? GetWorkTypeSet(WorkTypeDef type)
        {
            WorkConfigProfile? profile = WorkConfigStore.LoadEditingProfile(
                WorkConfigStore.LoadSelectedProfileName());
            if (profile == null || !profile.WorkTypes.TryGetValue(type.defName, out WorkTypeConfig? config)
                || config == null || string.IsNullOrWhiteSpace(config.EquipmentSetId))
            {
                return null;
            }

            return EquipmentSetStore.LoadCached()
                .FirstOrDefault(set => string.Equals(set.Id, config.EquipmentSetId, StringComparison.Ordinal));
        }

        private static void OpenEditor(OrderedWorkMod host, EquipmentSet? assigned)
        {
            if (assigned != null
                && EquipmentSetStore.LoadCached().Any(set => string.Equals(set.Id, assigned.Id, StringComparison.Ordinal)))
            {
                Find.WindowStack.Add(new Dialog_EquipmentEditor(host, assigned.Id));
                return;
            }

            Find.WindowStack.Add(new Dialog_EquipmentEditor(host));
        }
    }
}
