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
    internal static partial class EquipmentExecutionService
    {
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
                searchRadiusOverride, wholeMap, storeReplaced: true, out _);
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
    }
}