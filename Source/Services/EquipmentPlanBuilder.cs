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
    internal sealed class EquipmentPlanBuild
    {
        public EquipmentPlan Plan { get; set; } = new EquipmentPlan();
        public List<EquipmentSet> ActiveSets { get; } = new List<EquipmentSet>();
        public List<EquipmentTagState> TagStates { get; } = new List<EquipmentTagState>();
        public string? WorkTypeDefName { get; set; }
    }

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
            return Build(pawn, entry, catalog, sets, isApparelAvailable, activeWorkOverride).Plan;
        }

        public static EquipmentPlanBuild Build(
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
            EquipmentDiagnostics.Log("[OrderedWork][Plan] override="
                + (activeWorkOverride?.defName ?? "-")
                + " resolved=" + (workTypeDefName ?? "-")
                + " hasConfig=" + (profile != null && workTypeDefName != null
                    && profile.WorkTypes.ContainsKey(workTypeDefName)));
            if (workTypeDefName != null && profile != null
                && profile.WorkTypes.TryGetValue(workTypeDefName, out WorkTypeConfig? config)
                && config != null && !string.IsNullOrWhiteSpace(config.EquipmentSetId)
                && byId.TryGetValue(config.EquipmentSetId, out EquipmentSet? workSet))
            {
                active.Add(AsWorkTypeSet(workSet, workTypeDefName));
            }

            EquipmentOverrides overrides = EquipmentOverridesMapper.Build(entry);
            ApplyVanillaForcedApparel(pawn, catalog, overrides);
            EquipmentResolutionContext context = new EquipmentResolutionContext(
                catalog.Footprints,
                catalog.AllowedApparel,
                active,
                workTypeDefName,
                pawn.Drafted,
                overrides,
                isApparelAvailable,
                (left, right) => CanWearTogether(left, right, catalog.Body));
            foreach (EquipmentSet activeSet in active)
            {
                EquipmentDiagnostics.Log("[OrderedWork][PreWork] activeSet id=" + activeSet.Id
                    + " role=" + activeSet.Role
                    + " workType=" + (activeSet.WorkTypeDefName ?? "-"));
            }
            EquipmentPlan plan = EquipmentResolver.Resolve(context);
            PopulateInventoryAvailability(pawn, plan);
            EquipmentInventoryPruner.Normalize(entry, plan);
            ApplyInventoryOrder(entry, plan, active);
            HashSet<string> orderKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (EquipmentSet activeSet in active)
            {
                foreach (EquipmentEntry executionEntry in activeSet.ExecutionOrder ?? new List<EquipmentEntry>())
                {
                    if (executionEntry != null && orderKeys.Add(executionEntry.Key))
                    {
                        plan.ExecutionOrder.Add(executionEntry);
                    }
                }
            }

            EquipmentPlanBuild result = new EquipmentPlanBuild
            {
                Plan = plan,
                WorkTypeDefName = workTypeDefName
            };
            result.ActiveSets.AddRange(active);
            result.TagStates.AddRange(EquipmentTagAnalysis.Analyze(active, plan,
                BuildWornMap(pawn, catalog), pawn.Drafted,
                pawn.equipment?.Primary?.def?.defName));
            return result;
        }

        private static void ApplyVanillaForcedApparel(Pawn pawn,
            EquipmentCatalogSnapshot catalog, EquipmentOverrides overrides)
        {
            // Vanilla owns the forced-apparel list. Persisted forced_apparel
            // overrides are legacy data; using them after an unlock would keep
            // the old piece reserved forever.
            overrides.ForcedApparel.Clear();
            foreach (Apparel apparel in pawn.outfits?.forcedHandler?.ForcedApparel
                ?? Enumerable.Empty<Apparel>())
            {
                if (apparel?.def == null
                    || !catalog.Footprints.TryGetValue(apparel.def.defName,
                        out ApparelFootprint? footprint)
                    || footprint == null)
                {
                    continue;
                }
                foreach (ApparelSlotKey cell in footprint.Cells)
                {
                    overrides.ForcedApparel[cell] = apparel.def.defName;
                }
            }
        }

        private static Dictionary<ApparelSlotKey, string> BuildWornMap(Pawn pawn,
            EquipmentCatalogSnapshot catalog)
        {
            Dictionary<ApparelSlotKey, string> result =
                new Dictionary<ApparelSlotKey, string>();
            if (pawn?.apparel?.WornApparel == null)
            {
                return result;
            }
            foreach (Apparel item in pawn.apparel.WornApparel)
            {
                if (item?.def == null
                    || !catalog.Footprints.TryGetValue(item.def.defName, out ApparelFootprint? footprint)
                    || footprint == null)
                {
                    continue;
                }
                foreach (ApparelSlotKey cell in footprint.AllCells)
                {
                    result[cell] = item.def.defName;
                }
            }
            return result;
        }

        private static void PopulateInventoryAvailability(Pawn pawn, EquipmentPlan plan)
        {
            string? primary = pawn?.equipment?.Primary?.def?.defName;
            foreach (InventoryPlanEntry entry in plan.InventoryEntries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.DefName))
                {
                    continue;
                }
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(entry.DefName);
                entry.Carried = pawn == null
                    ? 0
                    : EquipmentStockService.CountUsableInventory(pawn, def);
                entry.Equipped = pawn != null
                    && pawn.equipment?.Primary is Thing equipped
                    && string.Equals(primary, entry.DefName,
                        StringComparison.Ordinal)
                    && EquipmentStockService.CanUseByBiocode(pawn, equipped)
                    ? 1 : 0;
            }
        }

        private static void ApplyInventoryOrder(PawnWorkOrder entry, EquipmentPlan plan,
            List<EquipmentSet> activeSets)
        {
            List<string> overrideDefs = new List<string>();
            foreach (PawnEquipmentOverride? value in entry.equipmentOverrides
                ?? new List<PawnEquipmentOverride>())
            {
                if (value != null && value.kind == "inventory" && !value.forbidden
                    && !overrideDefs.Contains(value.defName))
                {
                    overrideDefs.Add(value.defName);
                }
            }

            List<string> setDefs = new List<string>();
            foreach (EquipmentSet set in activeSets)
            {
                foreach (InventoryTarget target in set.Inventory ?? new List<InventoryTarget>())
                {
                    if (target != null && target.Expected > 0 && !setDefs.Contains(target.DefName))
                    {
                        setDefs.Add(target.DefName);
                    }
                }
                foreach (string defName in set.PrimaryEquipmentAlternatives
                    ?? new List<string>())
                {
                    if (!string.IsNullOrWhiteSpace(defName) && !setDefs.Contains(defName))
                    {
                        setDefs.Add(defName);
                    }
                }
            }

            List<string> activeDefs = plan.InventoryEntries
                .Where(value => value.FromSets > 0 || value.Delta > 0 || value.Target > 0)
                .Select(value => value.DefName)
                .ToList();
            List<string> order = EquipmentInventoryOrder.Merge(
                entry.inventoryOrder, overrideDefs, setDefs, activeDefs);
            entry.inventoryOrder = order;
            List<InventoryPlanEntry> entries = new List<InventoryPlanEntry>(plan.InventoryEntries);
            plan.InventoryEntries.Clear();
            plan.InventoryEntries.AddRange(
                EquipmentInventoryOrder.OrderEntries(entries, order));
        }

        private static bool CanWearTogether(string left, string right, BodyDef body)
        {
            ThingDef? leftDef = DefDatabase<ThingDef>.GetNamedSilentFail(left);
            ThingDef? rightDef = DefDatabase<ThingDef>.GetNamedSilentFail(right);
            if (leftDef?.apparel == null || rightDef?.apparel == null)
            {
                return true;
            }

            return ApparelUtility.CanWearTogether(leftDef, rightDef, body);
        }

        private static EquipmentSet AsWorkTypeSet(EquipmentSet set, string workTypeDefName)
        {
            return AsRoleSet(set, EquipmentSetRole.WorkType, workTypeDefName);
        }

        private static EquipmentSet AsRoleSet(EquipmentSet set, EquipmentSetRole role,
            string? workTypeDefName = null, int? assignmentOrder = null)
        {
            // The assignment context, not the saved set file role, decides how a
            // set participates in resolution. Assignment list order wins over the
            // set editor order.
            return new EquipmentSet
            {
                Id = set.Id,
                Name = set.Name,
                ModifiedUtc = set.ModifiedUtc,
                SchemaVersion = set.SchemaVersion,
                Role = role,
                Order = assignmentOrder ?? set.Order,
                WorkTypeDefName = role == EquipmentSetRole.WorkType ? workTypeDefName : null,
                PrimaryEquipmentAlternatives = new List<string>(set.PrimaryEquipmentAlternatives ?? new List<string>()),
                Cells = set.Cells,
                ExecutionOrder = new List<EquipmentEntry>(set.ExecutionOrder ?? new List<EquipmentEntry>()),
                Inventory = set.Inventory
            };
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

            for (int index = 0; index < ids.Count; index++)
            {
                string id = ids[index];
                if (byId.TryGetValue(id, out EquipmentSet? set) && set != null)
                {
                    active.Add(AsRoleSet(set, role, null, index));
                }
            }
        }

    }
}
