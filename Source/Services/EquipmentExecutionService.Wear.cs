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
                    new PathCostCache(), storeReplaced: true, jobs);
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
    }
}