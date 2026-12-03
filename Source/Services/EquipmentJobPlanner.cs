using System;
using System.Collections.Generic;
using OrderedWork.Core;
using OrderedWork.Data;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>
    /// Orchestrates plan -> concrete jobs. Job construction stays in
    /// EquipmentJobFactory; job selection/building helpers remain in the
    /// execution service until the next B5 slice.
    /// </summary>
    internal static class EquipmentJobPlanner
    {
        internal static List<Job> BuildDressJobs(
            Pawn pawn,
            PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets,
            WorkTypeDef? activeWorkOverride,
            int? searchRadiusOverride,
            bool wholeMap,
            out EquipmentPlan plan)
        {
            List<Job> jobs = new List<Job>();
            plan = new EquipmentPlan();
            if (!EquipmentExecutionService.CanExecute(pawn, entry))
            {
                return jobs;
            }

            Func<string, bool> available = defName =>
                EquipmentStockService.IsApparelAvailable(pawn, defName,
                    searchRadiusOverride, wholeMap);
            EquipmentPlanBuild build = EquipmentPlanBuilder.Build(
                pawn, entry!, catalog, sets, available, activeWorkOverride);
            plan = build.Plan;
            if (!pawn.Drafted)
            {
                EquipmentExecutionService.TrimFixedInventory(pawn, plan);
            }
            if (plan.Selections.Count == 0
                && string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                && plan.Inventory.Count == 0)
            {
                return jobs;
            }

            PathCostCache pathCosts = new PathCostCache();
            EquipmentExecutionService.BuildApparelJobs(pawn, plan, build.ActiveSets,
                catalog, searchRadiusOverride, wholeMap, pathCosts, jobs);
            Job? vanillaApparel = EquipmentExecutionService.TryBuildVanillaApparelJob(
                pawn, plan, catalog);
            if (vanillaApparel != null)
            {
                jobs.Add(vanillaApparel);
            }
            EquipmentExecutionService.BuildPrimaryJobs(pawn, entry!, plan,
                build.ActiveSets, searchRadiusOverride, wholeMap, pathCosts, jobs);
            EquipmentExecutionService.AddInventoryJobs(pawn, plan,
                searchRadiusOverride, wholeMap, pathCosts, jobs);
            return EquipmentExecutionService.OrderGroundByDistance(
                pawn, EquipmentExecutionService.OrderJobs(plan, jobs), pathCosts);
        }
    }
}
