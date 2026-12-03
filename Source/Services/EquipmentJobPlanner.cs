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
    /// Orchestrates plan -> concrete jobs. Job construction stays in
    /// EquipmentJobFactory; job selection/building helpers remain in the
    /// execution service until the next B5 slice.
    /// </summary>
    internal static class EquipmentJobPlanner
    {
        internal static Job? TryBuildVanillaApparelJob(Pawn pawn, EquipmentPlan plan,
            EquipmentCatalogSnapshot catalog)
        {
            if (plan.Selections.Count == 0)
            {
                return null;
            }
            ThinkResult result = new JobGiver_OptimizeApparel().TryIssueJobPackage(
                pawn, new JobIssueParams());
            Job? job = result.Job;
            if (job == null || job.def != JobDefOf.Wear
                || !(job.targetA.Thing is Apparel apparel)
                || !catalog.Footprints.TryGetValue(apparel.def.defName,
                    out ApparelFootprint? footprint)
                || footprint == null)
            {
                return null;
            }
            foreach (ApparelSlotKey cell in footprint.AllCells)
            {
                if (plan.ByCell.ContainsKey(cell))
                {
                    // Vanilla may only fill cells we did not claim. Never let its
                    // optimizer replace a tag-selected piece.
                    return null;
                }
            }
            EquipmentDiagnostics.Log("[OrderedWork][VanillaWear] queued " + apparel.LabelShort
                + " for " + pawn.LabelShort);
            return job;
        }

        internal static bool WornBlocksSelection(Pawn pawn, EquipmentSelection selection,
            Apparel candidate, IReadOnlyList<EquipmentSet> activeSets,
            EquipmentCatalogSnapshot catalog)
        {
            if (pawn?.apparel?.WornApparel == null)
            {
                return false;
            }
            (int Rank, int Order) candidatePriority = SelectionPriority(selection, activeSets);
            foreach (Apparel worn in pawn.apparel.WornApparel)
            {
                if (worn?.def == null || !Overlaps(worn, selection, catalog))
                {
                    continue;
                }
                if (IsForced(pawn, worn))
                {
                    return true;
                }
                (int Rank, int Order) wornPriority = WornPriority(worn, activeSets, catalog);
                EquipmentDiagnostics.Log("[OrderedWork][ApparelProbe] priority candidate="
                    + candidatePriority.Rank + ":" + candidatePriority.Order
                    + " worn=" + wornPriority.Rank + ":" + wornPriority.Order
                    + " candidateDef=" + selection.DefName
                    + " wornDef=" + worn.def.defName
                    + " forced=" + IsForced(pawn, worn));
                // Copies of the same Def are a quality/material choice; tag
                // priority must not override that comparison.
                if (string.Equals(candidate.def.defName, worn.def.defName,
                    StringComparison.Ordinal))
                {
                    return !EquipmentStockService.ShouldReplaceApparel(
                        pawn, worn, candidate);
                }
                if (candidatePriority.Rank < wornPriority.Rank
                    || (candidatePriority.Rank == wornPriority.Rank
                        && candidatePriority.Order < wornPriority.Order))
                {
                    return true;
                }
                // Different Defs are resolved by the plan and tag priority. The
                // selected alternative may replace a lower/equal-priority worn
                // alternative; stats are not comparable across different Defs.
                return false;
            }
            return false;
        }

        private static (int Rank, int Order) SelectionPriority(EquipmentSelection selection,
            IReadOnlyList<EquipmentSet> activeSets)
        {
            EquipmentSet? set = activeSets.FirstOrDefault(value =>
                string.Equals(value.Id, selection.SetId, StringComparison.Ordinal));
            return (EquipmentPriority.Rank(selection.Source), set?.Order ?? 0);
        }

        private static (int Rank, int Order) WornPriority(Apparel worn,
            IReadOnlyList<EquipmentSet> activeSets, EquipmentCatalogSnapshot catalog)
        {
            (int Rank, int Order) best = (int.MinValue, 0);
            if (!catalog.Footprints.TryGetValue(worn.def.defName, out ApparelFootprint? footprint)
                || footprint == null)
            {
                return best;
            }
            foreach (EquipmentSet set in activeSets)
            {
                if (set?.Cells == null)
                {
                    continue;
                }
                foreach (CellRule rule in set.Cells)
                {
                    if (rule == null || !footprint.AllCells.Contains(rule.Cell)
                        || rule.Alternatives == null
                        || !rule.Alternatives.Any(value => value != null
                            && string.Equals(value.DefName, worn.def.defName,
                                StringComparison.Ordinal)))
                    {
                        continue;
                    }
                    (int Rank, int Order) candidate =
                        (EquipmentPriority.Rank(set.Role), set.Order);
                    if (candidate.Rank < best.Rank
                        || (candidate.Rank == best.Rank && candidate.Order < best.Order))
                    {
                        best = candidate;
                    }
                }
            }
            return best;
        }

        private static bool Overlaps(Apparel worn, EquipmentSelection selection,
            EquipmentCatalogSnapshot catalog)
        {
            if (string.Equals(worn.def.defName, selection.DefName, StringComparison.Ordinal))
            {
                return true;
            }
            return catalog.Footprints.TryGetValue(worn.def.defName, out ApparelFootprint? footprint)
                && footprint != null
                && footprint.AllCells.Any(cell => selection.Cells.Contains(cell));
        }

        internal static bool ConflictsWithForced(Pawn pawn, EquipmentSelection selection,
            EquipmentCatalogSnapshot catalog)
        {
            if (pawn == null)
            {
                return false;
            }
            IEnumerable<Apparel> forced = pawn.outfits?.forcedHandler?.ForcedApparel
                ?? Enumerable.Empty<Apparel>();
            foreach (Apparel item in forced.Concat(pawn.apparel?.WornApparel ?? new List<Apparel>()))
            {
                if (item?.def == null || !IsForced(pawn, item))
                {
                    continue;
                }
                if (string.Equals(item.def.defName, selection.DefName, StringComparison.Ordinal))
                {
                    return true;
                }
                if (catalog.Footprints.TryGetValue(item.def.defName, out ApparelFootprint? footprint)
                    && footprint != null
                    && footprint.AllCells.Any(cell => selection.Cells.Contains(cell)))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsForced(Pawn pawn, Apparel apparel)
        {
            return pawn.outfits?.forcedHandler?.ForcedApparel?.Contains(apparel) == true
                || pawn.outfits?.forcedHandler?.IsForced(apparel) == true;
        }

        internal static void BuildApparelJobs(Pawn pawn, EquipmentPlan plan,
            IReadOnlyList<EquipmentSet> activeSets, EquipmentCatalogSnapshot catalog,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            HashSet<int> usedTargets = new HashSet<int>();
            foreach (EquipmentSelection selection in plan.Selections)
            {
                if (ConflictsWithForced(pawn, selection, catalog))
                {
                    EquipmentDiagnostics.Log("[OrderedWork][ApparelProbe] blockedByForced "
                        + selection.DefName);
                    continue;
                }
                Apparel? inventory = EquipmentStockService.FindInventoryApparel(
                    pawn, selection.DefName, usedTargets);
                Apparel? ground = EquipmentStockService.FindAvailableApparel(
                    pawn, selection.DefName, searchRadiusOverride, wholeMap, pathCosts);
                Apparel? apparel = EquipmentCandidateSelector.Best(inventory, ground);
                bool fromInventory = apparel != null && ReferenceEquals(apparel, inventory);
                EquipmentDiagnostics.Log("[OrderedWork][EquipProbe] selection=" + selection.DefName
                    + " source=" + (fromInventory ? "inventory" : "ground")
                    + " inventoryQ=" + ApparelComparer.Quality(inventory)
                    + " groundQ=" + ApparelComparer.Quality(ground));
                if (apparel == null || usedTargets.Contains(apparel.thingIDNumber))
                {
                    continue;
                }
                if (WornBlocksSelection(
                    pawn, selection, apparel, activeSets, catalog))
                {
                    EquipmentDiagnostics.Log("[OrderedWork][ApparelProbe] blockedByWorn "
                        + selection.DefName + " worn=" + apparel.LabelShort);
                    continue;
                }
                if (!WearEligibility.CanWear(pawn, apparel, playerForced: false))
                {
                    EquipmentDiagnostics.Log("[OrderedWork][ApparelProbe] eligibilityRejected "
                        + selection.DefName);
                    continue;
                }
                usedTargets.Add(apparel.thingIDNumber);
                jobs.Add(EquipmentJobFactory.Wear(apparel, fromInventory, true));
            }
        }
        internal static List<Job> OrderGroundByDistance(Pawn pawn, List<Job> jobs,
            PathCostCache pathCosts)
        {
            List<Job> remaining = jobs.Where(job => job != null
                    && EquipmentJobDefs.IsGroundWear(job)
                    && job.targetA.Thing?.Spawned == true)
                .ToList();
            if (remaining.Count < 2)
            {
                return jobs;
            }

            // Greedy nearest-neighbour route: after each ground item is worn,
            // the next target is measured from that item, not from the original
            // pawn position. Path cost includes walls and reachability.
            List<Job> route = new List<Job>(remaining.Count);
            IntVec3 current = pawn.Position;
            while (remaining.Count > 0)
            {
                Job best = remaining[0];
                float bestCost = pathCosts.Cost(pawn, best.targetA.Thing, current);
                for (int i = 1; i < remaining.Count; i++)
                {
                    float cost = pathCosts.Cost(pawn, remaining[i].targetA.Thing, current);
                    if (cost < bestCost)
                    {
                        best = remaining[i];
                        bestCost = cost;
                    }
                }
                route.Add(best);
                remaining.Remove(best);
                current = best.targetA.Thing.Position;
            }

            // Inventory wear is stationary and cheap. Do it first, then walk
            // the ground route, then leave the remaining jobs in their order.
            List<Job> result = new List<Job>(jobs.Count);
            result.AddRange(jobs.Where(job => job != null
                && EquipmentJobDefs.IsInventoryWear(job)));
            result.AddRange(route);
            result.AddRange(jobs.Where(job => job != null
                && !EquipmentJobDefs.IsInventoryWear(job)
                && !(EquipmentJobDefs.IsGroundWear(job)
                    && job.targetA.Thing?.Spawned == true)));
            return result;
        }

        internal static List<Job> OrderJobs(EquipmentPlan plan, List<Job> jobs)
        {
            if (plan.ExecutionOrder.Count == 0 || jobs.Count < 2)
            {
                return jobs;
            }

            List<Job> ordered = new List<Job>(jobs.Count);
            HashSet<Job> used = new HashSet<Job>();
            foreach (EquipmentEntry entry in plan.ExecutionOrder)
            {
                Job? match = null;
                if (entry.Kind == EquipmentEntryKind.ApparelCell
                    && plan.ByCell.TryGetValue(entry.Cell, out EquipmentSelection? selection))
                {
                    match = jobs.FirstOrDefault(job => EquipmentJobDefs.IsWearJob(job)
                        && job.targetA.Thing?.def.defName == selection.DefName);
                }
                else if (entry.Kind == EquipmentEntryKind.Weapon)
                {
                    match = jobs.FirstOrDefault(job => EquipmentJobDefs.IsEquipJob(job));
                }
                else if (entry.Kind == EquipmentEntryKind.InventoryItem)
                {
                    match = jobs.FirstOrDefault(job => job.def == JobDefOf.TakeInventory
                        && job.targetA.Thing?.def.defName == entry.DefName);
                }

                if (match != null && used.Add(match))
                {
                    ordered.Add(match);
                }
            }
            foreach (Job job in jobs)
            {
                if (used.Add(job))
                {
                    ordered.Add(job);
                }
            }
            return ordered;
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
        internal static void BuildPrimaryJobs(Pawn pawn, PawnWorkOrder entry,
            EquipmentPlan plan, IReadOnlyList<EquipmentSet> activeSets,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            List<string> primaryAlternatives = plan.PrimaryEquipmentAlternatives.Count > 0
                ? plan.PrimaryEquipmentAlternatives
                : (string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                    ? new List<string>()
                    : new List<string> { plan.PrimaryEquipmentDefName });
            string? currentPrimary = pawn.equipment?.Primary?.def.defName;
            string? forcedDef = ForcedPrimaryDefName(entry);
            EquipmentDiagnostics.Log("[OrderedWork][PrimaryProbe] " + pawn.LabelShort
                + " current=" + (currentPrimary ?? "none")
                + " alternatives=" + string.Join(",", primaryAlternatives)
                + " forced=" + (forcedDef ?? "none"));

            foreach (string defName in primaryAlternatives)
            {
                if (string.Equals(currentPrimary, defName, StringComparison.Ordinal))
                {
                    ThingWithComps? currentWeapon = pawn.equipment?.Primary;
                    if (currentWeapon != null
                        && TryBuildPrimaryUpgrade(pawn, currentWeapon,
                            searchRadiusOverride, wholeMap, pathCosts, jobs))
                    {
                        return;
                    }
                    return;
                }
                if (TryBuildPrimaryJob(pawn, defName, searchRadiusOverride, wholeMap, pathCosts, jobs))
                {
                    return;
                }
            }

            if (forcedDef == null)
            {
                return;
            }

            // Force fallback B: while the forced weapon is unavailable, let the
            // highest tag primary fill the hand without cancelling the force.
            foreach (EquipmentSet set in activeSets
                .OrderBy(value => EquipmentPriority.Rank(value.Role))
                .ThenBy(value => value.Order))
            {
                foreach (string defName in set.PrimaryEquipmentAlternatives
                    ?? new List<string>())
                {
                    if (string.Equals(defName, forcedDef, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (string.Equals(currentPrimary, defName, StringComparison.Ordinal))
                    {
                        return;
                    }
                    if (TryBuildPrimaryJob(pawn, defName, searchRadiusOverride, wholeMap, pathCosts, jobs))
                    {
                        return;
                    }
                }
            }
        }

        private static bool TryBuildPrimaryUpgrade(Pawn pawn, ThingWithComps current,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            ThingWithComps? candidate = EquipmentStockService.FindInventoryEquipment(
                pawn, current.def.defName);
            ThingWithComps? ground = EquipmentStockService.FindAvailableEquipment(
                pawn, current.def.defName, searchRadiusOverride, wholeMap, pathCosts);
            EquipmentDiagnostics.Log("[OrderedWork][WeaponProbe] " + pawn.LabelShort
                + " current=" + DescribeWeapon(current)
                + " inventory=" + DescribeWeapon(candidate)
                + " ground=" + DescribeWeapon(ground));
            if (candidate == null || !EquipmentStockService.IsBetterWeapon(candidate, current))
            {
                candidate = ground;
            }
            bool better = candidate != null
                && EquipmentStockService.IsBetterWeapon(candidate, current);
            EquipmentDiagnostics.Log("[OrderedWork][WeaponProbe] better=" + better
                + " candidate=" + DescribeWeapon(candidate));
            if (!better)
            {
                return false;
            }
            Job job = EquipmentJobFactory.Equip(candidate!, !candidate!.Spawned);
            jobs.Add(job);
            return true;
        }

        private static string DescribeWeapon(ThingWithComps? weapon)
        {
            if (weapon?.def == null)
            {
                return "none";
            }
            return weapon.def.defName
                + "(quality=" + (weapon.TryGetQuality(out QualityCategory quality)
                    ? quality.ToString() : "none")
                + ",stuff=" + (weapon.Stuff?.defName ?? "none")
                + ",hp=" + weapon.HitPoints + "/" + weapon.MaxHitPoints
                + ",score=" + EquipmentStockService.WeaponScore(weapon).ToString("0.###")
                + ")";
        }

        private static bool TryBuildPrimaryJob(Pawn pawn, string defName,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            ThingWithComps? equipment = EquipmentStockService.FindInventoryEquipment(
                pawn, defName);
            if (equipment != null)
            {
                jobs.Add(EquipmentJobFactory.Equip(equipment, true));
                return true;
            }

            equipment = EquipmentStockService.FindAvailableEquipment(
                pawn, defName, searchRadiusOverride, wholeMap, pathCosts);
            if (equipment != null)
            {
                jobs.Add(EquipmentJobFactory.Equip(equipment, false));
                return true;
            }
            return false;
        }

        private static string? ForcedPrimaryDefName(PawnWorkOrder? entry)
        {
            return entry?.equipmentOverrides?.FirstOrDefault(value => value != null
                && string.Equals(value.kind, "primary_equipment", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(value.defName))?.defName;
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
            Job? vanillaApparel = TryBuildVanillaApparelJob(
                pawn, plan, catalog);
            if (vanillaApparel != null)
            {
                jobs.Add(vanillaApparel);
            }
            BuildPrimaryJobs(pawn, entry!, plan,
                build.ActiveSets, searchRadiusOverride, wholeMap, pathCosts, jobs);
            AddInventoryJobs(pawn, plan,
                searchRadiusOverride, wholeMap, pathCosts, jobs);
            return OrderGroundByDistance(pawn, OrderJobs(plan, jobs), pathCosts);
        }
    }
}
