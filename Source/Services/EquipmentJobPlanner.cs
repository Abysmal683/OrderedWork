using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Jobs;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>
    /// Orchestrates plan -> concrete jobs. Apparel, primary, inventory and
    /// ordering have dedicated planners; concrete Job creation lives in
    /// EquipmentJobFactory.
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
            bool storeReplaced,
            out EquipmentPlan plan,
            bool primaryOnly = false,
            Job? sourceJob = null)
        {
            List<Job> jobs = new List<Job>();
            plan = new EquipmentPlan();
            if (!EquipmentExecutionService.CanExecute(pawn, entry))
            {
                return jobs;
            }

            PathCostCache pathCosts = new PathCostCache();
            int count = Math.Max(1, OrderedWorkMod.Settings?.equipmentAnchorSearchCount ?? 3);
            IntVec3 workCenter = EquipmentSearchOrigin.WorkCenterFor(pawn, sourceJob);
            List<Thing> anchors = activeWorkOverride != null
                ? DressingAnchorService.FindBest(pawn, activeWorkOverride, count,
                    pathCosts, workCenter, wholeMap)
                : new List<Thing>();
            EquipmentSearchOrigin? searchOrigin = anchors.Count > 0
                ? EquipmentSearchOrigin.FromAnchors(pawn, anchors,
                    searchRadiusOverride, wholeMap)
                : EquipmentSearchOrigin.FromJob(pawn, sourceJob, searchRadiusOverride,
                    wholeMap);
            Func<string, bool> available = defName =>
                EquipmentStockService.IsApparelAvailable(pawn, defName,
                    searchRadiusOverride, wholeMap, searchOrigin);
            EquipmentPlanBuild build = EquipmentPlanBuilder.Build(
                pawn, entry!, catalog, sets, available, activeWorkOverride);
            plan = build.Plan;
            if (plan.Selections.Count == 0
                && string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                && plan.Inventory.Count == 0)
            {
                return jobs;
            }

            if (!primaryOnly)
            {
                EquipmentApparelPlanner.BuildApparelJobs(pawn, plan, build.ActiveSets,
                    catalog, searchRadiusOverride, wholeMap, pathCosts, storeReplaced,
                    jobs, searchOrigin);
                Job? vanillaApparel = EquipmentApparelPlanner.TryBuildVanillaApparelJob(
                    pawn, plan, catalog);
                if (vanillaApparel != null)
                {
                    jobs.Add(vanillaApparel);
                }
            }
            EquipmentPrimaryPlanner.BuildPrimaryJobs(pawn, entry!, plan,
                build.ActiveSets, activeWorkOverride, sourceJob,
                searchRadiusOverride, wholeMap, pathCosts, jobs);
            if (!primaryOnly)
            {
                EquipmentInventoryPlanner.AddInventoryJobs(pawn, plan,
                    searchRadiusOverride, wholeMap, pathCosts, jobs);
            }
            return EquipmentJobOrderer.OrderGroundByDistance(pawn,
                EquipmentJobOrderer.OrderJobs(plan, jobs), pathCosts);
        }
    }
}
