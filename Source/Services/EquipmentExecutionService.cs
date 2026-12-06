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

            // Capture the active WorkType before interrupting or queueing: the
            // current job is the only source for the WorkType set in Equip now.
            WorkTypeDef? activeWork = ActiveWorkService.GetActiveWorkType(pawn);
            if (queue)
            {
                Job intent = EquipmentJobFactory.Intent();
                intent.count = searchRadiusOverride.HasValue
                    ? searchRadiusOverride.Value + 1 : 0;
                intent.playerForced = wholeMap;
                if (entry != null)
                {
                    entry.equipmentActiveWorkType = activeWork;
                }
                EquipmentDressTracker.Register(pawn, new[] { intent });
                pawn.jobs.jobQueue.EnqueueLast(intent, JobTag.Misc);
                return 1;
            }

            try
            {
                int cancelled = EquipmentJobScheduler.CancelAll(pawn);
                EquipmentJobScheduler.StopCurrentWork(pawn);
                OrderedWorkMod.DebugLog("Equip now " + pawn.LabelShort + ": cancelled "
                    + cancelled + " previous ordered job(s).",
                    OrderedWorkLogCategory.Equipment);
                EquipmentDiagnostics.Log("[OrderedWork][EquipProbe] " + pawn.LabelShort
                    + " activeWork=" + (activeWork?.defName ?? "-")
                    + " cancelled=" + cancelled
                    + " worn=" + (pawn.apparel?.WornApparel?.Count ?? 0)
                    + " inventory=" + (pawn.inventory?.innerContainer?.Count ?? 0));
                EquipmentPlan plan;
                List<Job> jobs = BuildDressJobs(
                    pawn,
                    entry,
                    catalog,
                    sets,
                    activeWork,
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
                    EquipmentJobScheduler.Queue(pawn, job, ref first, true);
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
                || !WearEligibility.CanWear(pawn, apparel, playerForced: true))
            {
                return false;
            }

            try
            {
                EquipmentJobScheduler.StopCurrentWork(pawn);
                Job job;
                Thing? container = apparel.ParentHolder as Thing;
                if (container == null
                    && apparel.ParentHolder is ThingOwner owner
                    && owner.Owner is Thing ownerThing)
                {
                    container = ownerThing;
                }
                if (container != null && container is Building)
                {
                    job = EquipmentJobFactory.WearFromOutfitStand(apparel, container, true);
                    job.playerForced = true;
                }
                else
                {
                    bool fromInventory = apparel.ParentHolder is Pawn_InventoryTracker;
                    job = EquipmentJobFactory.Wear(apparel, fromInventory, true);
                    job.playerForced = true;
                }
                EquipmentDressTracker.Register(pawn, new[] { job });
                EquipmentJobScheduler.StartOrQueue(pawn, job, false);
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Direct apparel equip failed: " + exception, 817239);
                return false;
            }
        }

        /// <summary>Queues one vanilla Equip job for an exact primary equipment copy.</summary>
        public static bool EquipPrimaryNow(Pawn pawn, ThingWithComps equipment, bool queue = false,
            bool lockAfterEquip = false)
        {
            if (pawn == null || pawn.jobs == null || pawn.equipment == null || equipment == null
                || equipment.Destroyed || pawn.Map == null
                || equipment.def.equipmentType != EquipmentType.Primary)
            {
                return false;
            }
            Thing? container = equipment.ParentHolder as Thing
                ?? (equipment.ParentHolder as ThingOwner)?.Owner as Thing;
            if (container is IThingHolder && container is not Pawn
                && container is not Corpse)
            {
                Log.Message("[OrderedWork][ManualEquip] stored primary pawn="
                    + pawn.LabelShort + " weapon=" + equipment.def.defName
                    + " container=" + container.def.defName
                    + " queue=" + queue + " lockAfter=" + lockAfterEquip);
                return EquipPrimaryFromContainer(pawn, equipment, container, queue,
                    lockAfterEquip);
            }
            if (!equipment.Spawned)
            {
                return false;
            }

            try
            {
                if (!queue)
                {
                    EquipmentJobScheduler.StopCurrentWork(pawn);
                }
                Job job = EquipmentJobFactory.Equip(equipment, false);
                EquipmentDressTracker.Register(pawn, new[] { job });
                EquipmentJobScheduler.StartOrQueue(pawn, job, queue);
                if (lockAfterEquip)
                {
                    PrimaryEquipmentPolicy.TryLockManualEquip(pawn, equipment);
                }
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Direct equipment equip failed: " + exception, 817240);
                return false;
            }
        }

        private static bool EquipPrimaryFromContainer(Pawn pawn, ThingWithComps equipment,
            Thing container, bool queue, bool lockAfterEquip)
        {
            if (container == null || !container.Spawned)
            {
                return false;
            }
            try
            {
                if (!queue)
                {
                    EquipmentJobScheduler.StopCurrentWork(pawn);
                }
                Job take = EquipmentJobFactory.TakeFromContainer(equipment, container,
                    equipment.stackCount);
                Job equip = EquipmentJobFactory.Equip(equipment, true);
                equip.playerForced = lockAfterEquip;
                EquipmentDressTracker.Register(pawn, new[] { take, equip });
                if (queue)
                {
                    pawn.jobs.jobQueue.EnqueueLast(take, JobTag.Misc);
                    pawn.jobs.jobQueue.EnqueueLast(equip, JobTag.Misc);
                }
                else
                {
                    pawn.jobs.StartJob(take, JobCondition.InterruptForced);
                    pawn.jobs.jobQueue.EnqueueLast(equip, JobTag.Misc);
                }
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Stored primary equip failed: " + exception,
                    817241);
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
                    EquipmentJobScheduler.CancelTarget(pawn, thing);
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
            WorkTypeDef? activeWork = entry.equipmentActiveWorkType;
            entry.equipmentActiveWorkType = null;
            return BuildDressJobs(pawn, entry, catalog, sets, activeWork,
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
                    EquipmentJobScheduler.CancelAll(pawn);
                }
                Func<string, bool> available = defName =>
                    EquipmentStockService.IsApparelAvailable(pawn, defName,
                        searchRadiusOverride, wholeMap);
                EquipmentPlanBuild build = EquipmentPlanBuilder.Build(
                    pawn, entry!, catalog, sets, available, null);
                List<Job> jobs = new List<Job>();
                EquipmentApparelPlanner.BuildApparelJobs(pawn, build.Plan,
                    build.ActiveSets, catalog, searchRadiusOverride, wholeMap,
                    new PathCostCache(), jobs);
                if (jobs.Count == 0)
                {
                    return 0;
                }
                bool first = true;
                foreach (Job job in jobs)
                {
                    EquipmentJobScheduler.Queue(pawn, job, ref first, true);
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
                EquipmentInventoryPlanner.AddInventoryJobs(pawn, build.Plan,
                    null, false, new PathCostCache(), jobs);
                if (jobs.Count == 0)
                {
                    return 0;
                }
                bool first = true;
                foreach (Job job in jobs)
                {
                    EquipmentJobScheduler.Queue(pawn, job, ref first, force: !queue, queue: queue);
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
                EquipmentJobScheduler.StopCurrentWork(pawn);
                Job drop = EquipmentJobFactory.DropPrimary(primary);
                EquipmentDressTracker.Register(pawn, new[] { drop });
                EquipmentJobScheduler.StartOrQueue(pawn, drop, false);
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

        public static bool EquipFromInventory(Pawn pawn, ThingWithComps weapon, bool queue = false,
            bool lockAfterEquip = false)
        {
            Log.Message("[OrderedWork][ManualEquip] inventory pawn=" + (pawn?.LabelShort ?? "-")
                + " weapon=" + (weapon?.def?.defName ?? "-")
                + " queue=" + queue
                + " lockAfter=" + lockAfterEquip
                + " setting=" + (OrderedWorkMod.Settings?.lockManualPrimary == true));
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
                    EquipmentJobScheduler.StopCurrentWork(pawn);
                }
                Job job = EquipmentJobFactory.Equip(weapon, true);
                job.playerForced = lockAfterEquip;
                EquipmentDressTracker.Register(pawn, new[] { job });
                EquipmentJobScheduler.StartOrQueue(pawn, job, queue);
                Log.Message("[OrderedWork][ManualEquip] inventory queued pawn="
                    + pawn.LabelShort + " manual=" + lockAfterEquip);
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
            bool stored = thing?.ParentHolder is ThingOwner
                || thing?.ParentHolder is Building;
            Thing? container = thing?.ParentHolder as Thing;
            if (container == null && thing?.ParentHolder is ThingOwner owner)
            {
                container = owner.Owner as Thing;
            }
            if (pawn?.jobs == null || pawn.inventory?.innerContainer == null
                || thing == null || thing.Destroyed || thing is Corpse
                || thing is Pawn || count <= 0
                || (!stored && (!thing.Spawned || thing.Map != pawn.Map))
                || !pawn.inventory.innerContainer.CanAcceptAnyOf(thing, true))
            {
                return false;
            }
            try
            {
                if (!queue)
                {
                    EquipmentJobScheduler.StopCurrentWork(pawn);
                }
                int actualCount = Mathf.Max(1, Mathf.Min(count, thing.stackCount));
                Job job = stored && container != null
                    ? EquipmentJobFactory.TakeFromContainer(thing, container, actualCount)
                    : EquipmentJobFactory.TakeInventory(thing, actualCount);
                EquipmentDressTracker.Register(pawn, new[] { job });
                EquipmentJobScheduler.StartOrQueue(pawn, job, queue);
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
                // Vanilla inventory dropping is immediate; it does not interrupt
                // the current job. Only equipment/drop jobs use a job.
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
                    EquipmentJobScheduler.StopCurrentWork(pawn);
                }
                Job job = EquipmentJobFactory.Wear(apparel, true, collectReplaced);
                job.playerForced = true;
                EquipmentDressTracker.Register(pawn, new[] { job });
                EquipmentJobScheduler.StartOrQueue(pawn, job, queue);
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
                    EquipmentJobScheduler.StopCurrentWork(pawn);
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

        internal static bool CanExecute(Pawn? pawn, PawnWorkOrder? entry)
        {
            return pawn != null && entry != null && pawn.Map != null && pawn.jobs != null
                && OrderedWorkMod.Settings != null && OrderedWorkMod.Settings.equipmentEnabled;
        }
    }
}
