using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Jobs;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    internal static class EquipmentExecutionService
    {
        public static int EquipNow(
            Pawn pawn,
            PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets,
            int? searchRadiusOverride = null,
            bool wholeMap = false,
            bool queue = false)
        {
            if (!CanExecute(pawn, entry))
            {
                return -1;
            }

            if (queue)
            {
                Job intent = EquipmentJobFactory.Intent();
                intent.count = searchRadiusOverride.HasValue
                    ? searchRadiusOverride.Value + 1 : 0;
                intent.playerForced = wholeMap;
                EquipmentDressTracker.Register(pawn, new[] { intent });
                pawn.jobs.jobQueue.EnqueueLast(intent, JobTag.Misc);
                return 1;
            }

            try
            {
                int cancelled = EquipmentDressTracker.CancelAll(pawn);
                StopCurrentWork(pawn);
                OrderedWorkMod.DebugLog("Equip now " + pawn.LabelShort + ": cancelled "
                    + cancelled + " previous ordered job(s).",
                    OrderedWorkLogCategory.Equipment);
                Log.Message("[OrderedWork][EquipProbe] " + pawn.LabelShort
                    + " cancelled=" + cancelled
                    + " worn=" + (pawn.apparel?.WornApparel?.Count ?? 0)
                    + " inventory=" + (pawn.inventory?.innerContainer?.Count ?? 0));
                EquipmentPlan plan;
                List<Job> jobs = BuildDressJobs(
                    pawn,
                    entry,
                    catalog,
                    sets,
                    null,
                    searchRadiusOverride,
                    wholeMap,
                    out plan);
                if (jobs.Count == 0)
                {
                    if (plan.Selections.Count == 0 && string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                        && plan.Inventory.Count == 0)
                    {
                        OrderedWorkMod.DebugLog("No active equipment plan for " + pawn.LabelShort
                            + "; vanilla behavior remains in control.", OrderedWorkLogCategory.Equipment);
                        return -1;
                    }
                    return 0;
                }

                bool first = true;
                foreach (Job job in jobs)
                {
                    Queue(pawn, job, ref first, true);
                }
                EquipmentDressTracker.Register(pawn, jobs);

                if (plan.MandatoryUncovered.Count > 0)
                {
                    OrderedWorkMod.DebugLog("Equip now for " + pawn.LabelShort + ": mandatory coverage uncovered: "
                        + string.Join(", ", plan.MandatoryUncovered.Select(cell => cell.ToString()))
                        + ".", OrderedWorkLogCategory.Equipment);
                }

                OrderedWorkMod.DebugLog("Equip now for " + pawn.LabelShort + ": queued " + jobs.Count
                    + " job(s), conflicts " + plan.Conflicts.Count + ".", OrderedWorkLogCategory.Equipment);
                return jobs.Count;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Equip now failed: " + exception, 817237);
                return -1;
            }
        }

        /// <summary>
        /// Queues one vanilla Wear job for an exact apparel copy selected from the
        /// pawn equipment picker. It does not create or reserve a Thing.
        /// </summary>
        public static bool EquipApparelNow(Pawn pawn, Apparel apparel)
        {
            if (pawn == null || pawn.jobs == null || apparel == null
                || apparel.Destroyed || apparel.Wearer != null || pawn.Map == null
                || !WearEligibility.CanWear(pawn, apparel, playerForced: false))
            {
                return false;
            }

            try
            {
                StopCurrentWork(pawn);
                Job job = EquipmentJobFactory.Wear(apparel, false, true);
                EquipmentDressTracker.Register(pawn, new[] { job });
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Direct apparel equip failed: " + exception, 817239);
                return false;
            }
        }

        /// <summary>Queues one vanilla Equip job for an exact primary equipment copy.</summary>
        public static bool EquipPrimaryNow(Pawn pawn, ThingWithComps equipment, bool queue = false)
        {
            if (pawn == null || pawn.jobs == null || pawn.equipment == null || equipment == null
                || equipment.Destroyed || !equipment.Spawned || pawn.Map == null
                || equipment.def.equipmentType != EquipmentType.Primary)
            {
                return false;
            }

            try
            {
                if (!queue)
                {
                    StopCurrentWork(pawn);
                }
                Job job = EquipmentJobFactory.Equip(equipment, false);
                EquipmentDressTracker.Register(pawn, new[] { job });
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc, queue);
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Direct equipment equip failed: " + exception, 817240);
                return false;
            }
        }

        public static int DropNonRequiredInventory(Pawn pawn, PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog, List<EquipmentSet> sets)
        {
            if (pawn?.inventory?.innerContainer == null || entry == null)
            {
                return -1;
            }
            try
            {
                Func<string, bool> available = defName =>
                    EquipmentStockService.IsApparelAvailable(pawn, defName, null, false);
                EquipmentPlanBuild build = EquipmentPlanBuilder.Build(
                    pawn, entry, catalog, sets, available, null);
                HashSet<string> required = new HashSet<string>(
                    build.Plan.InventoryEntries
                        .Where(value => value.Target > 0)
                        .Select(value => value.DefName),
                    StringComparer.Ordinal);
                List<Thing> drop = pawn.inventory.innerContainer
                    .Where(value => value != null && !required.Contains(value.def.defName))
                    .ToList();
                int count = 0;
                foreach (Thing thing in drop)
                {
                    EquipmentDressTracker.CancelTarget(pawn, thing);
                    if (DropInventory(pawn, thing, thing.stackCount))
                    {
                        count++;
                    }
                }
                return count;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Drop non-required inventory failed: " + exception, 817248);
                return -1;
            }
        }
        public static List<Job> BuildCurrentEquipmentJobs(Pawn pawn,
            int? searchRadiusOverride, bool wholeMap)
        {
            List<Job> jobs = new List<Job>();
            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            if (entry == null)
            {
                return jobs;
            }
            EquipmentCatalogSnapshot catalog = EquipmentCatalogBuilder.Build(pawn);
            List<EquipmentSet> sets = EquipmentSetStore.LoadCached();
            return BuildDressJobs(pawn, entry, catalog, sets, null,
                searchRadiusOverride, wholeMap, out _);
        }
        public static int EquipApparelOnlyNow(Pawn pawn, PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog, List<EquipmentSet> sets,
            int? searchRadiusOverride = null, bool wholeMap = false, bool queue = false)
        {
            if (!CanExecute(pawn, entry))
            {
                return -1;
            }
            try
            {
                if (!queue)
                {
                    EquipmentDressTracker.CancelAll(pawn);
                }
                Func<string, bool> available = defName =>
                    EquipmentStockService.IsApparelAvailable(pawn, defName,
                        searchRadiusOverride, wholeMap);
                EquipmentPlanBuild build = EquipmentPlanBuilder.Build(
                    pawn, entry!, catalog, sets, available, null);
                List<Job> jobs = new List<Job>();
                BuildApparelJobs(pawn, build.Plan, build.ActiveSets, catalog,
                    searchRadiusOverride, wholeMap, new PathCostCache(), jobs);
                if (jobs.Count == 0)
                {
                    return 0;
                }
                bool first = true;
                foreach (Job job in jobs)
                {
                    Queue(pawn, job, ref first, true);
                }
                EquipmentDressTracker.Register(pawn, jobs);
                return jobs.Count;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Apparel-only equip failed: " + exception, 817249);
                return -1;
            }
        }
        public static int FillRequiredInventory(Pawn pawn, PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog, List<EquipmentSet> sets, bool queue = false)
        {
            if (!CanExecute(pawn, entry))
            {
                return -1;
            }
            try
            {
                Func<string, bool> available = defName =>
                    EquipmentStockService.IsApparelAvailable(pawn, defName, null, false);
                EquipmentPlanBuild build = EquipmentPlanBuilder.Build(
                    pawn, entry!, catalog, sets, available, null);
                List<Job> jobs = new List<Job>();
                AddInventoryJobs(pawn, build.Plan, null, false, new PathCostCache(),
                    jobs);
                if (jobs.Count == 0)
                {
                    return 0;
                }
                bool first = true;
                foreach (Job job in jobs)
                {
                    Queue(pawn, job, ref first, force: !queue, queue: queue);
                }
                EquipmentDressTracker.Register(pawn, jobs);
                return jobs.Count;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Fill required inventory failed: " + exception, 817247);
                return -1;
            }
        }
        public static bool DropPrimary(Pawn pawn, bool toInventory)
        {
            ThingWithComps? primary = pawn?.equipment?.Primary;
            if (pawn == null || primary == null)
            {
                return false;
            }
            try
            {
                StopCurrentWork(pawn);
                Job drop = EquipmentJobFactory.DropPrimary(primary);
                EquipmentDressTracker.Register(pawn, new[] { drop });
                pawn.jobs.TryTakeOrderedJob(drop, JobTag.Misc);
                if (toInventory)
                {
                    EquipmentTransferTracker.Register(pawn, primary, true);
                }
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Drop primary failed: " + exception, 817241);
                return false;
            }
        }

        public static bool EquipFromInventory(Pawn pawn, ThingWithComps weapon, bool queue = false)
        {
            if (pawn?.inventory?.innerContainer == null || pawn.equipment == null || weapon == null
                || weapon.Destroyed || weapon.def.equipmentType != EquipmentType.Primary
                || !pawn.inventory.innerContainer.Contains(weapon)
                || !EquipmentStockService.CanEquipByBiocode(pawn, weapon))
            {
                return false;
            }
            try
            {
                if (!queue)
                {
                    StopCurrentWork(pawn);
                }
                Job job = EquipmentJobFactory.Equip(weapon, true);
                EquipmentDressTracker.Register(pawn, new[] { job });
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc, queue);
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Equip from inventory failed: " + exception, 817242);
                return false;
            }
        }

        public static bool TakeInventoryNow(Pawn pawn, Thing thing, int count, bool queue = false)
        {
            if (pawn?.jobs == null || pawn.inventory?.innerContainer == null
                || thing == null || thing.Destroyed || !thing.Spawned
                || thing.Map != pawn.Map || count <= 0)
            {
                return false;
            }
            try
            {
                if (!queue)
                {
                    StopCurrentWork(pawn);
                }
                int actualCount = Mathf.Max(1, Mathf.Min(count, thing.stackCount));
                Job job = EquipmentJobFactory.TakeInventory(thing, actualCount);
                EquipmentDressTracker.Register(pawn, new[] { job });
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc, queue);
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Take inventory failed: " + exception, 817246);
                return false;
            }
        }

        public static bool DropInventory(Pawn pawn, Thing thing, int count)
        {
            if (pawn?.inventory?.innerContainer == null || thing == null || thing.Destroyed
                || count <= 0)
            {
                return false;
            }
            try
            {
                StopCurrentWork(pawn);
                if (pawn.inventory.innerContainer.Contains(thing))
                {
                    return pawn.inventory.innerContainer.TryDrop(thing, ThingPlaceMode.Near,
                        Mathf.Min(count, thing.stackCount), out _);
                }
                if (pawn.carryTracker?.CarriedThing == thing
                    && pawn.carryTracker.innerContainer != null)
                {
                    return pawn.carryTracker.innerContainer.TryDrop(thing, ThingPlaceMode.Near,
                        Mathf.Min(count, thing.stackCount), out _);
                }
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Drop inventory item failed: " + exception, 817244);
            }
            return false;
        }
        public static bool EquipApparelFromInventory(Pawn pawn, Apparel apparel,
            bool collectReplaced = false, bool queue = false)
        {
            if (pawn?.apparel == null || pawn.inventory?.innerContainer == null
                || apparel == null || apparel.Destroyed
                || !pawn.inventory.innerContainer.Contains(apparel))
            {
                return false;
            }
            if (!WearEligibility.CanWear(pawn, apparel, playerForced: true))
            {
                return false;
            }
            try
            {
                if (!queue)
                {
                    StopCurrentWork(pawn);
                }
                Job job = EquipmentJobFactory.Wear(apparel, true, collectReplaced);
                job.playerForced = true;
                EquipmentDressTracker.Register(pawn, new[] { job });
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc, queue);
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Equip apparel from inventory failed: " + exception, 817245);
                return false;
            }
        }

        public static bool RemoveWornApparel(Pawn pawn, Apparel apparel, bool toInventory,
            bool prioritize = true, bool enqueueFirst = false)
        {
            if (pawn?.apparel == null || apparel == null || apparel.Destroyed
                || !pawn.apparel.WornApparel.Contains(apparel))
            {
                return false;
            }
            try
            {
                if (prioritize)
                {
                    StopCurrentWork(pawn);
                }
                Job remove = EquipmentJobFactory.RemoveWorn(apparel);
                EquipmentDressTracker.Register(pawn, new[] { remove });
                if (prioritize)
                {
                    pawn.jobs.StartJob(remove, JobCondition.InterruptForced);
                }
                else if (enqueueFirst)
                {
                    pawn.jobs.jobQueue.EnqueueFirst(remove, JobTag.Misc);
                }
                else
                {
                    pawn.jobs.jobQueue.EnqueueLast(remove, JobTag.Misc);
                }
                if (toInventory)
                {
                    EquipmentTransferTracker.Register(pawn, apparel, true);
                }
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Remove worn apparel failed: " + exception, 817243);
                return false;
            }
        }

        public static List<Job> BuildDressJobs(
            Pawn pawn,
            PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets,
            WorkTypeDef? activeWorkOverride,
            int? searchRadiusOverride,
            bool wholeMap,
            out EquipmentPlan plan)
        {
            return EquipmentJobPlanner.BuildDressJobs(pawn, entry, catalog, sets,
                activeWorkOverride, searchRadiusOverride, wholeMap, out plan);
        }

        internal static void BuildApparelJobs(Pawn pawn, EquipmentPlan plan,
            IReadOnlyList<EquipmentSet> activeSets, EquipmentCatalogSnapshot catalog,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            EquipmentJobPlanner.BuildApparelJobs(pawn, plan, activeSets, catalog,
                searchRadiusOverride, wholeMap, pathCosts, jobs);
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
                Log.Message("[OrderedWork][ApparelProbe] priority candidate="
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

        private static void StopCurrentWork(Pawn pawn)
        {
            EquipmentDressTracker.CancelAll(pawn);
            // CancelAll only knows jobs registered by this layer. A manual order
            // must also stop an unrelated current job so the pawn cannot keep
            // walking while starting the new wear/equip job.
            pawn.jobs?.ClearQueuedJobs(false);
            pawn.jobs?.StopAll(false, false);
        }

        internal static bool CanExecute(Pawn? pawn, PawnWorkOrder? entry)
        {
            return pawn != null && entry != null && pawn.Map != null && pawn.jobs != null
                && OrderedWorkMod.Settings != null && OrderedWorkMod.Settings.equipmentEnabled;
        }

        internal static void TrimFixedInventory(Pawn pawn, EquipmentPlan plan)
        {
            if (pawn.inventory?.innerContainer == null)
            {
                return;
            }

            foreach (KeyValuePair<string, InventoryRetentionMode> entry in plan.InventoryModes)
            {
                if (entry.Value != InventoryRetentionMode.Fixed)
                {
                    continue;
                }
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(entry.Key);
                if (def == null)
                {
                    continue;
                }
                plan.Inventory.TryGetValue(entry.Key, out int target);
                int excess = pawn.inventory.innerContainer.TotalStackCountOfDef(def) - target;
                if (excess <= 0)
                {
                    continue;
                }
                foreach (Thing thing in pawn.inventory.innerContainer
                    .Where(value => value.def == def).ToList())
                {
                    if (excess <= 0)
                    {
                        break;
                    }
                    int count = Math.Min(excess, thing.stackCount);
                    if (DropInventory(pawn, thing, count))
                    {
                        excess -= count;
                    }
                }
            }
        }

        internal static void AddInventoryJobs(
            Pawn pawn,
            EquipmentPlan plan,
            int? searchRadiusOverride,
            bool wholeMap,
            PathCostCache pathCosts,
            List<Job> jobs)
        {
            EquipmentJobPlanner.AddInventoryJobs(pawn, plan, searchRadiusOverride,
                wholeMap, pathCosts, jobs);
        }

        private static void Queue(Pawn pawn, Job job, ref bool first, bool force = false,
            bool queue = false)
        {
            if (queue)
            {
                pawn.jobs.jobQueue.EnqueueLast(job, JobTag.Misc);
                first = false;
                return;
            }
            // Automatic pre-work dressing waits for the current job. Equip now and
            // the gizmo intentionally interrupt so the result is visible immediately.
            if (force && first)
            {
                pawn.jobs.StartJob(job, JobCondition.InterruptForced);
                first = false;
                return;
            }

            bool working = pawn.jobs.curJob != null && !(pawn.jobs.curDriver is JobDriver_Wait);
            if (working)
            {
                pawn.jobs.jobQueue.EnqueueLast(job, JobTag.Misc);
                first = false;
                return;
            }

            if (first)
            {
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                first = false;
            }
            else
            {
                pawn.jobs.jobQueue.EnqueueLast(job, JobTag.Misc);
            }
        }
    }
}
