using System;
using System.Collections.Generic;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Jobs;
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
        internal static void BuildApparelJobs(Pawn pawn, EquipmentPlan plan,
            IReadOnlyList<EquipmentSet> activeSets, EquipmentCatalogSnapshot catalog,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            HashSet<int> usedTargets = new HashSet<int>();
            foreach (EquipmentSelection selection in plan.Selections)
            {
                if (EquipmentExecutionService.ConflictsWithForced(pawn, selection, catalog))
                {
                    Log.Message("[OrderedWork][ApparelProbe] blockedByForced "
                        + selection.DefName);
                    continue;
                }
                Apparel? inventory = EquipmentStockService.FindInventoryApparel(
                    pawn, selection.DefName, usedTargets);
                Apparel? ground = EquipmentStockService.FindAvailableApparel(
                    pawn, selection.DefName, searchRadiusOverride, wholeMap, pathCosts);
                Apparel? apparel = EquipmentCandidateSelector.Best(inventory, ground);
                bool fromInventory = apparel != null && ReferenceEquals(apparel, inventory);
                Log.Message("[OrderedWork][EquipProbe] selection=" + selection.DefName
                    + " source=" + (fromInventory ? "inventory" : "ground")
                    + " inventoryQ=" + ApparelComparer.Quality(inventory)
                    + " groundQ=" + ApparelComparer.Quality(ground));
                if (apparel == null || usedTargets.Contains(apparel.thingIDNumber))
                {
                    continue;
                }
                if (EquipmentExecutionService.WornBlocksSelection(
                    pawn, selection, apparel, activeSets, catalog))
                {
                    Log.Message("[OrderedWork][ApparelProbe] blockedByWorn "
                        + selection.DefName + " worn=" + apparel.LabelShort);
                    continue;
                }
                if (!WearEligibility.CanWear(pawn, apparel, playerForced: false))
                {
                    Log.Message("[OrderedWork][ApparelProbe] eligibilityRejected "
                        + selection.DefName);
                    continue;
                }
                usedTargets.Add(apparel.thingIDNumber);
                jobs.Add(EquipmentJobFactory.Wear(apparel, fromInventory, true));
            }
        }
        internal static void AddInventoryJobs(Pawn pawn, EquipmentPlan plan,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            if (pawn.Drafted || pawn.inventory?.innerContainer == null
                || plan.InventoryEntries.Count == 0)
            {
                return;
            }

            foreach (InventoryPlanEntry entry in plan.InventoryEntries)
            {
                if (entry.Target <= 0) continue;
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(entry.DefName);
                if (def == null) continue;
                int current = pawn.inventory.innerContainer.TotalStackCountOfDef(def)
                    + entry.Equipped;
                int remaining = entry.Target - current;
                if (remaining <= 0) continue;

                foreach (Thing thing in EquipmentStockService.FindMapItemsForInventory(
                    pawn, def, searchRadiusOverride, wholeMap, pathCosts))
                {
                    if (remaining <= 0) break;
                    int count = Math.Min(remaining, thing.stackCount);
                    if (count <= 0
                        || !pawn.inventory.innerContainer.CanAcceptAnyOf(thing, true))
                    {
                        continue;
                    }
                    jobs.Add(EquipmentJobFactory.TakeStack(thing, count));
                    remaining -= count;
                }
            }
        }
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
            BuildApparelJobs(pawn, plan, build.ActiveSets,
                catalog, searchRadiusOverride, wholeMap, pathCosts, jobs);
            Job? vanillaApparel = EquipmentExecutionService.TryBuildVanillaApparelJob(
                pawn, plan, catalog);
            if (vanillaApparel != null)
            {
                jobs.Add(vanillaApparel);
            }
            EquipmentExecutionService.BuildPrimaryJobs(pawn, entry!, plan,
                build.ActiveSets, searchRadiusOverride, wholeMap, pathCosts, jobs);
            AddInventoryJobs(pawn, plan,
                searchRadiusOverride, wholeMap, pathCosts, jobs);
            return EquipmentExecutionService.OrderGroundByDistance(
                pawn, EquipmentExecutionService.OrderJobs(plan, jobs), pathCosts);
        }
    }
}
