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
        public static int EquipNow(
            Pawn pawn,
            PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets,
            int? searchRadiusOverride = null,
            bool wholeMap = false,
            bool queue = false,
            bool primaryOnly = false)
        {
            if (!CanExecute(pawn, entry))
            {
                return -1;
            }

            // Capture the active WorkType before interrupting or queueing: the
            // current job is the only source for the WorkType set in Equip now.
            WorkTypeDef? activeWork = ActiveWorkService.GetActiveWorkType(pawn);
            bool effectiveWholeMap = wholeMap
                || (activeWork == null
                    && OrderedWorkMod.Settings?.equipmentIdleWholeMap == true);
            if (queue)
            {
                Job intent = EquipmentJobFactory.Intent();
                intent.count = searchRadiusOverride.HasValue
                    ? searchRadiusOverride.Value + 1 : 0;
                intent.playerForced = effectiveWholeMap;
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
                    storeReplaced: true,
                    out plan,
                    primaryOnly);
                jobs.AddRange(InventoryCleanupService.BuildJobs(pawn, plan,
                    sets, activeWork, dressJobs: jobs));
                if (jobs.Count == 0)
                {
                    if (plan.Selections.Count == 0 && string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                        && plan.Inventory.Count == 0)
                    {
                        OrderedWorkMod.DebugLog("No active equipment plan for " + pawn.LabelShort
                            + "; vanilla behavior remains in control.", OrderedWorkLogCategory.Equipment);
                        return -1;
                    }
                    PickUpAndHaulCompat.TryQueueUnload(pawn);
                    return 0;
                }

                bool first = true;
                foreach (Job job in jobs)
                {
                    EquipmentJobScheduler.Queue(pawn, job, ref first, true);
                }
                EquipmentDressTracker.Register(pawn, jobs);
                PickUpAndHaulCompat.TryQueueUnload(pawn);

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
        public static bool EquipFromInventory(Pawn pawn, ThingWithComps weapon, bool queue = false,
            bool lockAfterEquip = false)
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
                    EquipmentJobScheduler.StopCurrentWork(pawn);
                }
                Job job = EquipmentJobFactory.Equip(weapon, true);
                job.playerForced = lockAfterEquip;
                EquipmentDressTracker.Register(pawn, new[] { job });
                EquipmentJobScheduler.StartOrQueue(pawn, job, queue);
                return true;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Equip from inventory failed: " + exception, 817242);
                return false;
            }
        }
    }
}