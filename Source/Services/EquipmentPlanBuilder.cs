using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.Data;
using RimWorld;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>
    /// Translates the pawn's persisted equipment assignment into a pure resolution
    /// context. It reads current policy/config but does not touch inventory or jobs.
    /// </summary>
    internal static class EquipmentPlanBuilder
    {
        public static EquipmentPlan BuildPlan(
            Pawn pawn,
            PawnWorkOrder entry,
            EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets,
            Func<string, bool>? isApparelAvailable = null,
            WorkTypeDef? activeWorkOverride = null)
        {
            Dictionary<string, EquipmentSet> byId = sets.ToDictionary(value => value.Id, StringComparer.Ordinal);
            List<EquipmentSet> active = new List<EquipmentSet>();
            AddAssigned(entry, EquipmentSetRole.Mandatory, byId, active);
            AddAssigned(entry, EquipmentSetRole.Emergency, byId, active);
            AddAssigned(entry, EquipmentSetRole.Principal, byId, active);

            WorkTypeDef? activeWork = activeWorkOverride ?? ActiveWorkService.GetActiveWorkType(pawn);
            string? workTypeDefName = activeWork?.defName;
            WorkConfigProfile? profile = WorkConfigStore.LoadCachedActive().Profile;
            if (workTypeDefName != null && profile != null
                && profile.WorkTypes.TryGetValue(workTypeDefName, out WorkTypeConfig? config)
                && config != null && !string.IsNullOrWhiteSpace(config.EquipmentSetId)
                && byId.TryGetValue(config.EquipmentSetId, out EquipmentSet? workSet))
            {
                active.Add(workSet);
            }

            EquipmentOverrides overrides = BuildOverrides(entry);
            EquipmentResolutionContext context = new EquipmentResolutionContext(
                catalog.Footprints,
                catalog.AllowedApparel,
                active,
                workTypeDefName,
                pawn.Drafted,
                overrides,
                isApparelAvailable);
            return EquipmentResolver.Resolve(context);
        }

        private static void AddAssigned(
            PawnWorkOrder entry,
            EquipmentSetRole role,
            Dictionary<string, EquipmentSet> byId,
            List<EquipmentSet> active)
        {
            List<string>? ids = role switch
            {
                EquipmentSetRole.Mandatory => entry.mandatoryEquipmentSetIds,
                EquipmentSetRole.Emergency => entry.emergencyEquipmentSetIds,
                EquipmentSetRole.Principal => entry.principalEquipmentSetIds,
                _ => null
            };
            if (ids == null)
            {
                return;
            }

            foreach (string id in ids)
            {
                if (byId.TryGetValue(id, out EquipmentSet? set) && set != null)
                {
                    active.Add(set);
                }
            }
        }

        private static EquipmentOverrides BuildOverrides(PawnWorkOrder entry)
        {
            EquipmentOverrides result = new EquipmentOverrides();
            foreach (PawnEquipmentOverride value in entry.equipmentOverrides)
            {
                if (value == null)
                {
                    continue;
                }

                switch (value.kind)
                {
                    case "forced_apparel":
                        result.ForcedApparel[new ApparelSlotKey(
                            value.bodyDefName,
                            value.bodyPartGroupDefName,
                            value.apparelLayerDefName)] = value.defName;
                        break;
                    case "primary_equipment":
                        result.PrimaryEquipmentDefName = value.defName;
                        break;
                    case "inventory":
                        result.Inventory[value.defName] = value.forbidden ? -1 : value.count;
                        break;
                }
            }
            return result;
        }
    }
}
