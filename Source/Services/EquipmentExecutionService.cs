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
                Job intent = JobMaker.MakeJob(EquipmentJobDefs.Intent);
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
                Job job = JobMaker.MakeJob(EquipmentJobDefs.GroundStore, apparel);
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
                Job job = JobMaker.MakeJob(JobDefOf.Equip, equipment);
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
                    searchRadiusOverride, wholeMap, jobs);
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
                AddInventoryJobs(pawn, build.Plan, null, false, jobs);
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
                Job drop = JobMaker.MakeJob(JobDefOf.DropEquipment, primary);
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
                Job job = JobMaker.MakeJob(
                    EquipmentJobDefs.EquipFromInventory, weapon);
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
                Job job = JobMaker.MakeJob(JobDefOf.TakeCountToInventory, thing);
                job.count = Mathf.Max(1, Mathf.Min(count, thing.stackCount));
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
                Job job = JobMaker.MakeJob(collectReplaced
                    ? EquipmentJobDefs.InventoryStore
                    : EquipmentJobDefs.InventoryDrop, apparel);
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
                Job remove = JobMaker.MakeJob(JobDefOf.RemoveApparel, apparel);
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
            List<Job> jobs = new List<Job>();
            plan = new EquipmentPlan();
            if (!CanExecute(pawn, entry))
            {
                return jobs;
            }

            Func<string, bool> available = defName =>
                EquipmentStockService.IsApparelAvailable(pawn, defName, searchRadiusOverride, wholeMap);
            EquipmentPlanBuild build = EquipmentPlanBuilder.Build(
                pawn,
                entry!,
                catalog,
                sets,
                available,
                activeWorkOverride);
            plan = build.Plan;
            if (!pawn.Drafted)
            {
                TrimFixedInventory(pawn, plan);
            }
            if (plan.Selections.Count == 0 && string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                && plan.Inventory.Count == 0)
            {
                return jobs;
            }

            BuildApparelJobs(pawn, plan, build.ActiveSets, catalog, searchRadiusOverride, wholeMap, jobs);
            Job? vanillaApparel = TryBuildVanillaApparelJob(pawn, plan, catalog);
            if (vanillaApparel != null)
            {
                jobs.Add(vanillaApparel);
            }
            BuildPrimaryJobs(pawn, entry!, plan, build.ActiveSets, searchRadiusOverride, wholeMap, jobs);
            AddInventoryJobs(pawn, plan, searchRadiusOverride, wholeMap, jobs);
            return OrderGroundByDistance(pawn, OrderJobs(plan, jobs));
        }

        private static void BuildApparelJobs(Pawn pawn, EquipmentPlan plan,
            IReadOnlyList<EquipmentSet> activeSets, EquipmentCatalogSnapshot catalog,
            int? searchRadiusOverride, bool wholeMap, List<Job> jobs)
        {
            HashSet<int> usedTargets = new HashSet<int>();
            foreach (EquipmentSelection selection in plan.Selections)
            {
                if (ConflictsWithForced(pawn, selection, catalog))
                {
                    Log.Message("[OrderedWork][ApparelProbe] blockedByForced "
                        + selection.DefName);
                    continue;
                }
                Apparel? inventory = EquipmentStockService.FindInventoryApparel(
                    pawn, selection.DefName, usedTargets);
                Apparel? ground = EquipmentStockService.FindAvailableApparel(
                    pawn,
                    selection.DefName,
                    searchRadiusOverride,
                    wholeMap);
                Apparel? apparel = BestApparelSource(inventory, ground);
                bool fromInventory = apparel != null && ReferenceEquals(apparel, inventory);
                Log.Message("[OrderedWork][EquipProbe] selection=" + selection.DefName
                    + " source=" + (fromInventory ? "inventory" : "ground")
                    + " inventoryQ=" + ApparelQuality(inventory)
                    + " groundQ=" + ApparelQuality(ground));
                if (apparel == null || usedTargets.Contains(apparel.thingIDNumber))
                {
                    continue;
                }
                if (WornBlocksSelection(pawn, selection, apparel, activeSets, catalog))
                {
                    Log.Message("[OrderedWork][ApparelProbe] blockedByWorn "
                        + selection.DefName + " worn=" + apparel.LabelShort);
                    OrderedWorkMod.DebugLog("Equip now " + pawn.LabelShort
                        + ": skipped " + selection.DefName
                        + " because worn gear has priority or better stats.",
                        OrderedWorkLogCategory.Equipment);
                    continue;
                }
                if (!WearEligibility.CanWear(pawn, apparel, playerForced: false))
                {
                    Log.Message("[OrderedWork][ApparelProbe] eligibilityRejected "
                        + selection.DefName);
                    OrderedWorkMod.DebugLog("Equip now " + pawn.LabelShort
                        + ": skipped " + selection.DefName
                        + " because wear eligibility rejected it.",
                        OrderedWorkLogCategory.Equipment);
                    continue;
                }
                usedTargets.Add(apparel.thingIDNumber);
                OrderedWorkMod.DebugLog("Equip now " + pawn.LabelShort + ": selected "
                    + selection.DefName + " from " + (fromInventory ? "inventory" : "ground") + ".",
                    OrderedWorkLogCategory.Equipment);
                Job wear = JobMaker.MakeJob(
                    EquipmentJobDefs.ForSource(fromInventory, store: true), apparel);
                Log.Message("[OrderedWork][ApparelProbe] job=" + wear.def.defName
                    + " target=" + selection.DefName);
                jobs.Add(wear);
            }
        }

        private static Job? TryBuildVanillaApparelJob(Pawn pawn, EquipmentPlan plan,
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
            Log.Message("[OrderedWork][VanillaWear] queued " + apparel.LabelShort
                + " for " + pawn.LabelShort);
            return job;
        }

        private static void BuildPrimaryJobs(Pawn pawn, PawnWorkOrder entry,
            EquipmentPlan plan, IReadOnlyList<EquipmentSet> activeSets,
            int? searchRadiusOverride, bool wholeMap, List<Job> jobs)
        {
            List<string> primaryAlternatives = plan.PrimaryEquipmentAlternatives.Count > 0
                ? plan.PrimaryEquipmentAlternatives
                : (string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                    ? new List<string>()
                    : new List<string> { plan.PrimaryEquipmentDefName });
            string? currentPrimary = pawn.equipment?.Primary?.def.defName;
            string? forcedDef = ForcedPrimaryDefName(entry);
            Log.Message("[OrderedWork][PrimaryProbe] " + pawn.LabelShort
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
                            searchRadiusOverride, wholeMap, jobs))
                    {
                        return;
                    }
                    return;
                }
                if (TryBuildPrimaryJob(pawn, defName, searchRadiusOverride, wholeMap, jobs))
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
                    if (TryBuildPrimaryJob(pawn, defName, searchRadiusOverride, wholeMap, jobs))
                    {
                        return;
                    }
                }
            }
        }

        private static bool TryBuildPrimaryUpgrade(Pawn pawn, ThingWithComps current,
            int? searchRadiusOverride, bool wholeMap, List<Job> jobs)
        {
            ThingWithComps? candidate = EquipmentStockService.FindInventoryEquipment(
                pawn, current.def.defName);
            ThingWithComps? ground = EquipmentStockService.FindAvailableEquipment(
                pawn, current.def.defName, searchRadiusOverride, wholeMap);
            Log.Message("[OrderedWork][WeaponProbe] " + pawn.LabelShort
                + " current=" + DescribeWeapon(current)
                + " inventory=" + DescribeWeapon(candidate)
                + " ground=" + DescribeWeapon(ground));
            if (candidate == null || !EquipmentStockService.IsBetterWeapon(candidate, current))
            {
                candidate = ground;
            }
            bool better = candidate != null
                && EquipmentStockService.IsBetterWeapon(candidate, current);
            Log.Message("[OrderedWork][WeaponProbe] better=" + better
                + " candidate=" + DescribeWeapon(candidate));
            if (!better)
            {
                return false;
            }
            Job job = candidate!.Spawned
                ? JobMaker.MakeJob(JobDefOf.Equip, candidate)
                : JobMaker.MakeJob(EquipmentJobDefs.EquipFromInventory, candidate);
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
            int? searchRadiusOverride, bool wholeMap, List<Job> jobs)
        {
            ThingWithComps? equipment = EquipmentStockService.FindInventoryEquipment(
                pawn, defName);
            if (equipment != null)
            {
                jobs.Add(JobMaker.MakeJob(
                    EquipmentJobDefs.EquipFromInventory, equipment));
                return true;
            }

            equipment = EquipmentStockService.FindAvailableEquipment(
                pawn, defName, searchRadiusOverride, wholeMap);
            if (equipment != null)
            {
                jobs.Add(JobMaker.MakeJob(JobDefOf.Equip, equipment));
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

        private static Apparel? BestApparelSource(Apparel? inventory, Apparel? ground)
        {
            if (inventory == null)
            {
                return ground;
            }
            if (ground == null)
            {
                return inventory;
            }
            return EquipmentStockService.CompareApparel(ground, inventory) > 0
                ? ground
                : inventory;
        }

        private static int ApparelQuality(Apparel? apparel)
        {
            return apparel != null && apparel.TryGetQuality(out QualityCategory quality)
                ? (int)quality : 0;
        }

        private static bool WornBlocksSelection(Pawn pawn, EquipmentSelection selection,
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

        private static bool ConflictsWithForced(Pawn pawn, EquipmentSelection selection,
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

        private static List<Job> OrderGroundByDistance(Pawn pawn, List<Job> jobs)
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
                float bestCost = EquipmentStockService.PathCost(
                    pawn, best.targetA.Thing, current);
                for (int i = 1; i < remaining.Count; i++)
                {
                    float cost = EquipmentStockService.PathCost(
                        pawn, remaining[i].targetA.Thing, current);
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

        private static List<Job> OrderJobs(EquipmentPlan plan, List<Job> jobs)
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
        private static void StopCurrentWork(Pawn pawn)
        {
            EquipmentDressTracker.CancelAll(pawn);
            // CancelAll only knows jobs registered by this layer. A manual order
            // must also stop an unrelated current job so the pawn cannot keep
            // walking while starting the new wear/equip job.
            pawn.jobs?.ClearQueuedJobs(false);
            pawn.jobs?.StopAll(false, false);
        }

        private static bool CanExecute(Pawn? pawn, PawnWorkOrder? entry)
        {
            return pawn != null && entry != null && pawn.Map != null && pawn.jobs != null
                && OrderedWorkMod.Settings != null && OrderedWorkMod.Settings.equipmentEnabled;
        }

        private static void TrimFixedInventory(Pawn pawn, EquipmentPlan plan)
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

        private static void AddInventoryJobs(
            Pawn pawn,
            EquipmentPlan plan,
            int? searchRadiusOverride,
            bool wholeMap,
            List<Job> jobs)
        {
            if (pawn.Drafted || pawn.inventory?.innerContainer == null
                || plan.InventoryEntries.Count == 0)
            {
                return;
            }

            foreach (InventoryPlanEntry entry in plan.InventoryEntries)
            {
                if (entry.Target <= 0)
                {
                    continue;
                }

                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(entry.DefName);
                if (def == null)
                {
                    continue;
                }

                int current = pawn.inventory.innerContainer.TotalStackCountOfDef(def)
                    + entry.Equipped;
                int remaining = entry.Target - current;
                if (remaining <= 0)
                {
                    continue;
                }

                foreach (Thing thing in EquipmentStockService.FindMapItemsForInventory(
                    pawn, def, searchRadiusOverride, wholeMap))
                {
                    if (remaining <= 0)
                    {
                        break;
                    }
                    int count = Math.Min(remaining, thing.stackCount);
                    if (count <= 0 || !pawn.inventory.innerContainer.CanAcceptAnyOf(thing, true))
                    {
                        continue;
                    }

                    Job job = JobMaker.MakeJob(JobDefOf.TakeInventory, thing);
                    job.count = count;
                    jobs.Add(job);
                    remaining -= count;
                }
            }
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
