using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>
    /// Owns the final handoff from a job list to RimWorld's job tracker.
    /// Cancellation and queue removal live here so no caller can end a job
    /// before removing the queued jobs that would immediately replace it.
    /// </summary>
    internal static class EquipmentJobScheduler
    {
        internal static void StopCurrentWork(Pawn pawn)
        {
            EquipmentDressTracker.CancelAll(pawn);
            pawn.jobs?.ClearQueuedJobs(false);
            pawn.jobs?.StopAll(false, false);
        }

        internal static void Queue(Pawn pawn, Job job, ref bool first,
            bool force = false, bool queue = false)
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
            bool working = pawn.jobs.curJob != null
                && !(pawn.jobs.curDriver is JobDriver_Wait);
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