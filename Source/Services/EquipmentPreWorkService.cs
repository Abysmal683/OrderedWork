using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Config;
using OrderedWork.Data;
using OrderedWork.Jobs;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    internal static class EquipmentPreWorkService
    {
        public static List<Job> BuildRestoreBefore(Pawn pawn, Job newJob)
        {
            if (pawn == null || newJob == null
                || !EquipmentWorkSessionTracker.TryGet(pawn, out EquipmentWorkSession? session)
                || session == null)
            {
                return new List<Job>();
            }
            if (pawn.Drafted)
            {
                return new List<Job>();
            }
            WorkTypeDef? nextWorkType = newJob.workGiverDef?.workType;
            Log.Message("[OrderedWork][B6] restore check pawn=" + pawn.LabelShort
                + " session=" + session.WorkTypeDefName
                + " next=" + (nextWorkType?.defName ?? "-")
                + " job=" + newJob.def.defName);
            if (nextWorkType != null
                && string.Equals(nextWorkType.defName, session.WorkTypeDefName,
                    StringComparison.Ordinal))
            {
                return new List<Job>();
            }
            if (EquipmentJobDefs.IsWearJob(newJob)
                || EquipmentJobDefs.IsEquipJob(newJob)
                || newJob.def == JobDefOf.RemoveApparel
                || newJob.def == JobDefOf.DropEquipment
                || IsShortActivity(newJob))
            {
                return new List<Job>();
            }

            List<Job> restore = new List<Job>();
            foreach (Apparel apparel in session.CivilianApparel)
            {
                if (apparel == null || apparel.Destroyed || apparel.Wearer == pawn)
                {
                    continue;
                }
                bool fromInventory = apparel.ParentHolder is Pawn_InventoryTracker;
                if (!fromInventory && !apparel.Spawned)
                {
                    continue;
                }
                restore.Add(EquipmentJobFactory.Wear(apparel, fromInventory, true));
            }
            EquipmentWorkSessionTracker.Clear(pawn);
            return restore;
        }
        private static bool IsShortActivity(Job job)
        {
            if (job?.def == null) return true;
            if (job.def.defName.StartsWith("Wait", StringComparison.Ordinal))
            {
                return true;
            }
            switch (job.def.defName)
            {
                case "Ingest":
                case "LayDown":
                case "Wait":
                case "Goto":
                case "Idle":
                case "Wander":
                case "Meditate":
                case "Joy":
                case "StandAndBeSociallyActive":
                    return true;
                default:
                    return false;
            }
        }
        public static void EnqueueRestore(Pawn pawn, Job newJob, List<Job> restore)
        {
            if (pawn?.jobs?.jobQueue == null || newJob == null || restore == null)
            {
                return;
            }
            EquipmentDressTracker.Register(pawn, restore, manual: false);
            pawn.jobs.jobQueue.EnqueueLast(newJob, null);
            for (int index = restore.Count - 1; index >= 0; index--)
            {
                pawn.jobs.jobQueue.EnqueueFirst(restore[index], JobTag.Misc);
            }
            Log.Message("[OrderedWork][B6] restore citizen pawn=" + pawn.LabelShort
                + " jobs=" + restore.Count + " next=" + newJob.def.defName);
        }
        private static List<Job> BuildCivilianStoreJobs(Pawn pawn, Job newJob,
            EquipmentWorkSession session, EquipmentPlan plan,
            EquipmentCatalogSnapshot catalog)
        {
            List<Job> jobs = new List<Job>();
            PathCostCache pathCosts = new PathCostCache();
            Thing? target = newJob.targetA.Thing ?? newJob.targetB.Thing;
            IntVec3 origin = target != null
                && (target is Building_WorkTable || target is Building_Bed)
                ? target.Position : pawn.Position;
            HashSet<string> selectedDefs = new HashSet<string>(
                plan.Selections.Select(value => value.DefName),
                StringComparer.Ordinal);
            HashSet<ApparelSlotKey> plannedCells = new HashSet<ApparelSlotKey>(
                plan.Selections.SelectMany(value => value.Cells));
            foreach (Apparel apparel in session.CivilianApparel)
            {
                if (apparel == null || apparel.Destroyed || apparel.Wearer != pawn
                    || apparel.def == null
                    || selectedDefs.Contains(apparel.def.defName)
                    || pawn.outfits?.forcedHandler?.IsForced(apparel) == true)
                {
                    continue;
                }
                if (!catalog.Footprints.TryGetValue(apparel.def.defName,
                        out ApparelFootprint? footprint)
                    || footprint == null
                    || !footprint.AllCells.Any(plannedCells.Contains))
                {
                    // Only remove a civilian piece when a planned selection
                    // actually occupies its slot. A helmet with no helmet tag
                    // must stay on.
                    continue;
                }
                EquipmentAnchor anchor = EquipmentAnchorResolver.FindStorageForItem(
                    pawn, apparel, pathCosts, origin);
                Job remove = EquipmentJobFactory.RemoveWorn(apparel);
                EquipmentTransferTracker.Register(pawn, apparel, true, anchor);
                jobs.Add(remove);
            }
            return jobs;
        }

        public static bool TryPrepare(Pawn? pawn, Job? newJob,
            List<Job>? leadingJobs = null)
        {
            if (pawn != null && newJob?.workGiverDef != null)
            {
                Log.Message("[OrderedWork][PreWork] begin pawn=" + pawn.LabelShort
                    + " work=" + newJob.workGiverDef.defName
                    + " job=" + newJob.def.defName
                    + " forced=" + newJob.playerForced);
            }
            if (pawn == null || newJob?.def == null || newJob.workGiverDef == null
                || OrderedWorkMod.Settings == null || !OrderedWorkMod.Settings.equipmentEnabled
                || !pawn.IsColonistPlayerControlled || pawn.Downed || pawn.Drafted || pawn.InMentalState
                || pawn.jobs?.jobQueue == null || pawn.jobs.jobQueue.AnyPlayerForced)
            {
                return false;
            }

            if (!EquipmentPreWorkRules.ShouldPrepare(
                newJob.workGiverDef.defName,
                newJob.def.defName,
                newJob.playerForced,
                fromQueue: false))
            {
                Log.Message("[OrderedWork][PreWork] skip pawn=" + pawn.LabelShort
                    + " work=" + newJob.workGiverDef.defName
                    + " job=" + newJob.def.defName
                    + " forced=" + newJob.playerForced);
                return false;
            }

            Log.Message("[OrderedWork][PreWork] allowed pawn=" + pawn.LabelShort
                + " work=" + newJob.workGiverDef.defName
                + " workType=" + (newJob.workGiverDef.workType?.defName ?? "-"));
            EquipmentWorkSession? session = EquipmentWorkSessionTracker.BeginOrContinue(
                pawn, newJob.workGiverDef.workType);

            if (EquipmentDressTracker.HasQueued(pawn))
            {
                Log.Message("[OrderedWork][PreWork] skip pawn=" + pawn.LabelShort
                    + " equipment already queued");
                return false;
            }

            try
            {
                PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
                if (entry == null)
                {
                    return false;
                }

                EquipmentCatalogSnapshot catalog = EquipmentCatalogBuilder.Build(pawn);
                List<EquipmentSet> sets = EquipmentSetStore.LoadCached();
                EquipmentPlan plan;
                List<Job> jobs = EquipmentExecutionService.BuildDressJobs(
                    pawn,
                    entry,
                    catalog,
                    sets,
                    newJob.workGiverDef.workType,
                    null,
                    false,
                    out plan);
                if (leadingJobs != null && leadingJobs.Count > 0)
                {
                    jobs.InsertRange(0, leadingJobs);
                }
                if (jobs.Count == 0)
                {
                    Log.Message("[OrderedWork][PreWork] no jobs pawn="
                        + pawn.LabelShort + " work=" + newJob.workGiverDef.defName
                        + " workType=" + (newJob.workGiverDef.workType?.defName ?? "-")
                        + " selections=" + plan.Selections.Count
                        + " defs=" + string.Join(",", plan.Selections.Select(value => value.DefName)));
                    return false;
                }

                if (session != null)
                {
                    List<Job> storeJobs;
                    try
                    {
                        storeJobs = BuildCivilianStoreJobs(pawn, newJob, session,
                            plan, catalog);
                    }
                    catch (Exception exception)
                    {
                        Log.ErrorOnce("[Ordered Work] Civilian storage failed: "
                            + exception, 817251);
                        storeJobs = new List<Job>();
                    }
                    if (storeJobs.Count > 0)
                    {
                        Log.Message("[OrderedWork][B6] store civilian pawn="
                            + pawn.LabelShort + " count=" + storeJobs.Count);
                        jobs.InsertRange(0, storeJobs);
                    }
                }

                EquipmentDressTracker.Register(pawn, jobs, manual: false);
                pawn.jobs.jobQueue.EnqueueLast(newJob, null);
                for (int index = jobs.Count - 1; index >= 0; index--)
                {
                    pawn.jobs.jobQueue.EnqueueFirst(jobs[index], JobTag.Misc);
                }

                EquipmentDiagnostics.Log("[OrderedWork][Autonomy] trigger=work-type "
                    + newJob.workGiverDef.defName + " pawn=" + pawn.LabelShort
                    + " radius=" + (OrderedWorkMod.Settings?.equipmentSearchRadius ?? -1)
                    + " wholeMap=false jobs=" + jobs.Count
                    + " queued=" + pawn.jobs.jobQueue.Count);
                return true;
            }
            catch (Exception exception)
            {
                EquipmentJobScheduler.CancelQueued(pawn);
                pawn.jobs?.jobQueue?.RemoveAll(pawn, job => ReferenceEquals(job, newJob));
                Log.ErrorOnce("[Ordered Work] Pre-work dressing failed: " + exception, 817239);
                return false;
            }
        }
    }
}
