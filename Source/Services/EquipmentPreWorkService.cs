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
        public static bool TryPrepare(Pawn? pawn, Job? newJob)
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
            EquipmentWorkSessionTracker.BeginOrContinue(
                pawn, newJob.workGiverDef.workType);
            EquipmentAnchor anchor = EquipmentAnchorResolver.FindForJob(pawn,
                newJob, null, new PathCostCache());
            Log.Message("[OrderedWork][PreWork] anchor pawn=" + pawn.LabelShort
                + " kind=" + anchor.Kind);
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
                if (jobs.Count == 0)
                {
                    Log.Message("[OrderedWork][PreWork] no jobs pawn="
                        + pawn.LabelShort + " work=" + newJob.workGiverDef.defName
                        + " workType=" + (newJob.workGiverDef.workType?.defName ?? "-")
                        + " selections=" + plan.Selections.Count
                        + " defs=" + string.Join(",", plan.Selections.Select(value => value.DefName)));
                    return false;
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
