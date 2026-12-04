using System.Collections.Generic;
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
        internal static int CancelAll(Pawn pawn) =>
            EquipmentDressTracker.CancelAll(pawn);

        internal static int CancelFor(Pawn pawn, Thing target) =>
            EquipmentDressTracker.CancelFor(pawn, target);

        internal static int CancelTarget(Pawn pawn, Thing target) =>
            EquipmentDressTracker.CancelTarget(pawn, target);

        internal static int CancelAllAndForced(Pawn pawn) =>
            EquipmentDressTracker.CancelAllAndForced(pawn);

        internal static int CancelManualAndForced(Pawn pawn) =>
            EquipmentDressTracker.CancelManualAndForced(pawn);

        internal static int CancelQueued(Pawn pawn) =>
            EquipmentDressTracker.CancelQueued(pawn);
        internal static void StopCurrentWork(Pawn pawn)
        {
            Job? current = pawn.jobs?.curJob;
            EquipmentDressTracker.CancelAll(pawn);
            // CancelAll may already have ended the tracked current job and
            // started an unrelated queued one. Only end the original job.
            if (current != null && ReferenceEquals(pawn.jobs?.curJob, current))
            {
                // Manual actions start their own job immediately after this call.
                // Starting the next think-tree job here triggers pre-work first
                // and can swallow the manual equip/take action.
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,
                    startNewJob: false);
            }
        }

        internal static void EnqueueAutonomous(Pawn pawn, IEnumerable<Job> jobs)
        {
            if (pawn?.jobs?.jobQueue == null || jobs == null) return;
            foreach (Job job in jobs)
            {
                if (job != null)
                {
                    pawn.jobs.jobQueue.EnqueueLast(job, JobTag.Misc);
                }
            }
        }
        internal static void StartOrQueue(Pawn pawn, Job job, bool queue)
        {
            if (queue)
            {
                pawn.jobs.jobQueue.EnqueueLast(job, JobTag.Misc);
            }
            else
            {
                // Manual actions are explicit priority; only shift queues.
                pawn.jobs.StartJob(job, JobCondition.InterruptForced);
            }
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
