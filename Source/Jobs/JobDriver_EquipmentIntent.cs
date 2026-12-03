using System.Collections.Generic;
using OrderedWork.Services;
using Verse;
using Verse.AI;

namespace OrderedWork.Jobs
{
    /// <summary>
    /// Deferred equipment plan. Shift-click queues this intent, so the concrete
    /// jobs are rebuilt against the pawn's state when the intent starts.
    /// </summary>
    public class JobDriver_EquipmentIntent : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            yield return Toils_General.Do(ExecuteIntent);
        }

        private void ExecuteIntent()
        {
            int? radius = job.count > 0 ? job.count - 1 : (int?)null;
            bool wholeMap = job.playerForced;
            List<Job> jobs = EquipmentExecutionService.BuildCurrentEquipmentJobs(
                pawn, radius, wholeMap);
            if (jobs.Count == 0)
            {
                EndJobWith(JobCondition.Succeeded);
                return;
            }

            EquipmentDressTracker.Register(pawn, jobs);
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                pawn.jobs.jobQueue.EnqueueFirst(jobs[i], JobTag.Misc);
            }
            EquipmentDiagnostics.Log("[OrderedWork][EquipIntent] " + pawn.LabelShort
                + " replanned " + jobs.Count + " job(s) at execution.");
            EndJobWith(JobCondition.Succeeded);
        }
    }
}
