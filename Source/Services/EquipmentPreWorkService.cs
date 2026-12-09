using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Config;
using OrderedWork.Data;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    internal static class EquipmentPreWorkService
    {
        public static bool TryPrepare(Pawn? pawn, Job? newJob, bool fromQueue)
        {
            if (pawn != null && newJob?.workGiverDef != null)
            {
                EquipmentDiagnostics.Log("[OrderedWork][PreWork] begin pawn=" + pawn.LabelShort
                    + " work=" + newJob.workGiverDef.defName
                    + " job=" + newJob.def.defName
                    + " forced=" + newJob.playerForced
                    + " fromQueue=" + fromQueue);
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
                fromQueue))
            {
                EquipmentDiagnostics.Log("[OrderedWork][PreWork] skip pawn=" + pawn.LabelShort
                    + " work=" + newJob.workGiverDef.defName
                    + " job=" + newJob.def.defName
                    + " forced=" + newJob.playerForced);
                return false;
            }

            EquipmentDiagnostics.Log("[OrderedWork][PreWork] allowed pawn=" + pawn.LabelShort
                + " work=" + newJob.workGiverDef.defName
                + " workType=" + (newJob.workGiverDef.workType?.defName ?? "-"));
            if (!TryReserveWorkTargets(pawn, newJob))
            {
                EquipmentDiagnostics.Log("[OrderedWork][PreWork] skip pawn="
                    + pawn.LabelShort + " work=" + newJob.workGiverDef.defName
                    + " target already reserved");
                return false;
            }
            if (EquipmentDressTracker.HasQueued(pawn))
            {
                ReleaseWorkTargets(pawn, newJob);
                EquipmentDiagnostics.Log("[OrderedWork][PreWork] skip pawn=" + pawn.LabelShort
                    + " equipment already queued");
                return false;
            }

            try
            {
                PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
                if (entry == null)
                {
                    ReleaseWorkTargets(pawn, newJob);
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
                    out plan,
                    sourceJob: newJob);
                if (!PickUpAndHaulCompat.IsAvailableFor(pawn))
                {
                    jobs.AddRange(InventoryCleanupService.BuildJobs(pawn, plan,
                        sets, newJob.workGiverDef.workType,
                        ignoreBusy: true, dressJobs: jobs));
                }
                if (jobs.Count == 0)
                {
                    EquipmentDiagnostics.Log("[OrderedWork][PreWork] no jobs pawn="
                        + pawn.LabelShort + " work=" + newJob.workGiverDef.defName
                        + " workType=" + (newJob.workGiverDef.workType?.defName ?? "-")
                        + " selections=" + plan.Selections.Count
                        + " defs=" + string.Join(",", plan.Selections.Select(value => value.DefName))
                        + " inventory=" + string.Join(",", plan.InventoryEntries.Select(value =>
                            value.DefName + ":" + value.Missing + "/" + value.Target)));
                    ReleaseWorkTargets(pawn, newJob);
                    return false;
                }

                EquipmentDressTracker.Register(pawn, jobs, manual: false);
                // StartJob(fromQueue) may leave the job in the queue; remove
                // any existing copy before inserting the equipment jobs.
                pawn.jobs.jobQueue.RemoveAll(pawn,
                    job => ReferenceEquals(job, newJob));
                if (fromQueue)
                {
                    pawn.jobs.jobQueue.EnqueueFirst(newJob, null);
                }
                else
                {
                    pawn.jobs.jobQueue.EnqueueLast(newJob, null);
                }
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
                ReleaseWorkTargets(pawn, newJob);
                pawn.jobs?.jobQueue?.RemoveAll(pawn, job => ReferenceEquals(job, newJob));
                Log.ErrorOnce("[Ordered Work] Pre-work dressing failed: " + exception, 817239);
                return false;
            }
        }

        private static bool TryReserveWorkTargets(Pawn? pawn, Job? job)
        {
            if (pawn?.Map?.reservationManager == null || job == null)
            {
                return false;
            }
            try
            {
                foreach (LocalTargetInfo target in WorkTargets(job))
                {
                    if (!target.HasThing || target.Thing == null)
                    {
                        continue;
                    }
                    if (!pawn.Reserve(target, job, 1, -1, null, false))
                    {
                        ReleaseWorkTargets(pawn, job);
                        return false;
                    }
                }
                return true;
            }
            catch
            {
                ReleaseWorkTargets(pawn, job);
                return false;
            }
        }

        private static void ReleaseWorkTargets(Pawn? pawn, Job? job)
        {
            if (pawn?.Map?.reservationManager == null || job == null)
            {
                return;
            }
            foreach (LocalTargetInfo target in WorkTargets(job))
            {
                if (target.HasThing && target.Thing != null)
                {
                    pawn.Map.reservationManager.Release(target, pawn, job);
                }
            }
        }

        private static IEnumerable<LocalTargetInfo> WorkTargets(Job? job)
        {
            if (job == null)
            {
                yield break;
            }
            yield return job.targetA;
            yield return job.targetB;
            yield return job.targetC;
        }
    }
}
