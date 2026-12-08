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

            Thing? anchor = DressingAnchorService.FindNearest(pawn, activeWorkOverride);
            int? anchorRadius = anchor != null
                ? searchRadiusOverride ?? DressingAnchorService.RadiusFor(anchor)
                : searchRadiusOverride;
            EquipmentSearchOrigin? searchOrigin = anchor != null
                ? EquipmentSearchOrigin.FromCenter(pawn,
                    anchor.InteractionCell.IsValid ? anchor.InteractionCell : anchor.Position,
                    anchorRadius, wholeMap)
                : EquipmentSearchOrigin.FromJob(pawn, sourceJob, anchorRadius,
                    wholeMap);
            Func<string, bool> available = defName =>
                EquipmentStockService.IsApparelAvailable(pawn, defName,
                    anchorRadius, wholeMap, searchOrigin);
            EquipmentPlanBuild build = EquipmentPlanBuilder.Build(
                pawn, entry!, catalog, sets, available, activeWorkOverride);
            plan = build.Plan;
            if (plan.Selections.Count == 0
                && string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                && plan.Inventory.Count == 0)
            {
                return jobs;
            }

            PathCostCache pathCosts = new PathCostCache();
            if (!primaryOnly)
            {
                EquipmentApparelPlanner.BuildApparelJobs(pawn, plan, build.ActiveSets,
                    catalog, anchorRadius, wholeMap, pathCosts, jobs, searchOrigin);
                Job? vanillaApparel = EquipmentApparelPlanner.TryBuildVanillaApparelJob(
                    pawn, plan, catalog);
                if (vanillaApparel != null)
                {
                    jobs.Add(vanillaApparel);
                }
            }
            EquipmentPrimaryPlanner.BuildPrimaryJobs(pawn, entry!, plan,
                build.ActiveSets, searchRadiusOverride, wholeMap, pathCosts, jobs);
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
