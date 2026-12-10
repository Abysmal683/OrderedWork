using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using OrderedWork.Jobs;

namespace OrderedWork.Services
{
    /// <summary>
    /// Tracks only the jobs created by the equipment execution layer. Weak pawn keys
    /// avoid retaining pawns across saves or map destruction.
    /// </summary>
    internal static class EquipmentDressTracker
    {
        private sealed class State
        {
            public readonly HashSet<Job> Jobs = new HashSet<Job>();
            public readonly HashSet<Job> ManualJobs = new HashSet<Job>();
        }

        internal static int Version { get; private set; }

        internal static void NotifyApparelChanged()
        {
            Version++;
        }

        private static readonly ConditionalWeakTable<Pawn, State> states =
            new ConditionalWeakTable<Pawn, State>();

        public static void Register(Pawn? pawn, IEnumerable<Job>? jobs, bool manual = true)
        {
            if (pawn == null || jobs == null)
            {
                return;
            }

            State state = states.GetOrCreateValue(pawn);
            foreach (Job job in jobs)
            {
                if (job == null)
                {
                    continue;
                }
                state.Jobs.Add(job);
                if (manual)
                {
                    state.ManualJobs.Add(job);
                }
            }
            Version++;
        }

        public static bool HasCancelable(Pawn? pawn)
        {
            if (HasManual(pawn))
            {
                return true;
            }
            if (pawn?.jobs == null)
            {
                return false;
            }
            if (pawn.jobs.curJob?.playerForced == true)
            {
                return true;
            }
            return pawn.jobs.jobQueue != null
                && pawn.jobs.jobQueue.Any(queued => queued?.job?.playerForced == true);
        }

        public static bool HasManual(Pawn? pawn)
        {
            if (pawn?.jobs == null || !states.TryGetValue(pawn, out State? state))
            {
                return false;
            }
            CleanCompleted(pawn, state);
            return state.ManualJobs.Count > 0;
        }

        public static int CancelTarget(Pawn? pawn, Thing? thing)
        {
            if (pawn?.jobs == null || thing == null
                || !states.TryGetValue(pawn, out State? state))
            {
                return 0;
            }
            HashSet<Job> matches = new HashSet<Job>(state.ManualJobs.Where(job =>
                job?.targetA.Thing == thing));
            return CancelSet(pawn, state, matches, removeAllWhenEmpty: true);
        }

        public static int CancelManual(Pawn? pawn)
        {
            if (pawn?.jobs == null || !states.TryGetValue(pawn, out State? state))
            {
                return 0;
            }
            return CancelSet(pawn, state, state.ManualJobs, removeAllWhenEmpty: true);
        }

        public static int CancelAllAndForced(Pawn? pawn)
        {
            if (pawn?.jobs == null)
            {
                return 0;
            }
            int removed = CancelAll(pawn);
            if (pawn.jobs.jobQueue != null)
            {
                int before = pawn.jobs.jobQueue.Count;
                pawn.jobs.jobQueue.RemoveAll(pawn, job => job != null && job.playerForced);
                removed += before - pawn.jobs.jobQueue.Count;
            }
            if (pawn.jobs.curJob?.playerForced == true)
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                removed++;
            }
            return removed;
        }

        public static int CancelManualAndForced(Pawn? pawn)
        {
            if (pawn?.jobs == null)
            {
                return 0;
            }
            int removed = CancelManual(pawn);
            if (pawn.jobs.jobQueue != null)
            {
                int before = pawn.jobs.jobQueue.Count;
                pawn.jobs.jobQueue.RemoveAll(pawn, job => job != null && job.playerForced);
                removed += before - pawn.jobs.jobQueue.Count;
            }
            if (pawn.jobs.curJob?.playerForced == true)
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                removed++;
            }
            return removed;
        }

        private static void CleanCompleted(Pawn pawn, State state)
        {
            state.Jobs.RemoveWhere(job => !IsPending(pawn, job));
            state.ManualJobs.RemoveWhere(job => !IsPending(pawn, job));
            if (state.Jobs.Count == 0)
            {
                states.Remove(pawn);
            }
        }

        private static bool IsPending(Pawn pawn, Job job)
        {
            if (job == null)
            {
                return false;
            }
            if (pawn.jobs.curJob == job)
            {
                return true;
            }
            return pawn.jobs.jobQueue != null
                && pawn.jobs.jobQueue.Any(queued => queued?.job == job);
        }

        private static int CancelSet(Pawn pawn, State state, HashSet<Job> jobs,
            bool removeAllWhenEmpty)
        {
            int removed = 0;
            // Remove queued jobs first. Ending the current job can immediately
            // start the next queued job, which would then escape cancellation.
            if (pawn.jobs.jobQueue != null)
            {
                int before = pawn.jobs.jobQueue.Count;
                pawn.jobs.jobQueue.RemoveAll(pawn, job => job != null && jobs.Contains(job));
                removed += before - pawn.jobs.jobQueue.Count;
            }
            if (pawn.jobs.curJob != null && jobs.Contains(pawn.jobs.curJob))
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                removed++;
            }
            foreach (Job job in jobs)
            {
                state.Jobs.Remove(job);
            }
            jobs.Clear();
            if (removeAllWhenEmpty && state.Jobs.Count == 0)
            {
                states.Remove(pawn);
            }
            return removed;
        }

        public static bool IsTracked(Pawn? pawn, Job? job)
        {
            return pawn != null && job != null
                && states.TryGetValue(pawn, out State? state)
                && state.Jobs.Contains(job);
        }

        public static List<Apparel> PendingApparel(Pawn? pawn)
        {
            List<Apparel> result = new List<Apparel>();
            if (pawn?.jobs == null)
            {
                return result;
            }

            AddPending(pawn.jobs.curJob, result);
            if (pawn.jobs.jobQueue != null)
            {
                foreach (QueuedJob queued in pawn.jobs.jobQueue)
                {
                    AddPending(queued?.job, result);
                }
            }
            return result;
        }

        private static void AddPending(Job? job, List<Apparel> result)
        {
            if (job == null || !EquipmentJobDefs.IsWearJob(job)
                || !(job.targetA.Thing is Apparel apparel)
                || apparel.Destroyed)
            {
                return;
            }
            if (!result.Contains(apparel))
            {
                result.Add(apparel);
            }
        }

        public sealed class PendingInventoryJob
        {
            public Thing Thing = null!;
            public int Count;
        }

        public static List<ThingWithComps> PendingEquip(Pawn? pawn)
        {
            List<ThingWithComps> result = new List<ThingWithComps>();
            if (pawn?.jobs == null)
            {
                return result;
            }
            AddPendingEquip(pawn.jobs.curJob, result);
            if (pawn.jobs.jobQueue != null)
            {
                foreach (QueuedJob queued in pawn.jobs.jobQueue)
                {
                    AddPendingEquip(queued?.job, result);
                }
            }
            return result;
        }

        public static List<PendingInventoryJob> PendingInventory(Pawn? pawn)
        {
            List<PendingInventoryJob> result = new List<PendingInventoryJob>();
            if (pawn?.jobs == null)
            {
                return result;
            }
            AddPendingInventory(pawn, pawn.jobs.curJob, result);
            if (pawn.jobs.jobQueue != null)
            {
                foreach (QueuedJob queued in pawn.jobs.jobQueue)
                {
                    AddPendingInventory(pawn, queued?.job, result);
                }
            }
            return result;
        }

        private static void AddPendingEquip(Job? job, List<ThingWithComps> result)
        {
            if (job == null || !EquipmentJobDefs.IsEquipJob(job)
                || !(job.targetA.Thing is ThingWithComps equipment)
                || equipment.Destroyed)
            {
                return;
            }
            if (!result.Contains(equipment))
            {
                result.Add(equipment);
            }
        }

        private static void AddPendingInventory(Pawn pawn, Job? job,
            List<PendingInventoryJob> result)
        {
            if ((job?.def != JobDefOf.TakeInventory && job?.def != JobDefOf.TakeCountToInventory)
                || !(job.targetA.Thing is Thing thing)
                || thing.Destroyed
                || pawn.inventory?.innerContainer == null
                || pawn.inventory.innerContainer.Contains(thing))
            {
                return;
            }
            if (result.Any(value => value.Thing == thing))
            {
                return;
            }
            result.Add(new PendingInventoryJob
            {
                Thing = thing,
                Count = Mathf.Max(1, Mathf.Min(job.count <= 0 ? thing.stackCount : job.count,
                    thing.stackCount))
            });
        }

        public static bool HasQueued(Pawn? pawn)
        {
            if (pawn?.jobs?.jobQueue == null || !states.TryGetValue(pawn, out State? state))
            {
                return false;
            }

            foreach (QueuedJob queued in pawn.jobs.jobQueue)
            {
                if (queued?.job != null && state.Jobs.Contains(queued.job))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool HasCurrent(Pawn? pawn)
        {
            return pawn?.jobs?.curJob != null
                && IsTracked(pawn, pawn.jobs.curJob);
        }

        public static void Unregister(Pawn? pawn, Job? job)
        {
            if (pawn == null || job == null || !states.TryGetValue(pawn, out State? state))
            {
                return;
            }

            state.Jobs.Remove(job);
            if (state.Jobs.Count == 0)
            {
                states.Remove(pawn);
            }
            Version++;
        }

        public static int CancelFor(Pawn? pawn, Thing? target)
        {
            if (pawn == null || target == null || !states.TryGetValue(pawn, out State? state)
                || pawn.jobs == null)
            {
                return 0;
            }

            int removed = 0;
            // Queue first: ending the current job may start the next queued job.
            if (pawn.jobs.jobQueue != null)
            {
                int before = pawn.jobs.jobQueue.Count;
                pawn.jobs.jobQueue.RemoveAll(pawn, job =>
                    job != null && state.Jobs.Contains(job) && JobTargets(job, target));
                removed += before - pawn.jobs.jobQueue.Count;
            }
            if (pawn.jobs.curJob != null && state.Jobs.Contains(pawn.jobs.curJob)
                && JobTargets(pawn.jobs.curJob, target))
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                removed++;
            }
            return removed;
        }

        private static bool JobTargets(Job job, Thing target)
        {
            return job.targetA.Thing == target || job.targetB.Thing == target
                || job.targetC.Thing == target;
        }

        public static int CancelQueued(Pawn? pawn)
        {
            if (pawn?.jobs?.jobQueue == null || !states.TryGetValue(pawn, out State? state))
            {
                return 0;
            }

            int before = pawn.jobs.jobQueue.Count;
            pawn.jobs.jobQueue.RemoveAll(pawn, job => job != null && state.Jobs.Contains(job));
            int removed = before - pawn.jobs.jobQueue.Count;
            states.Remove(pawn);
            return removed;
        }

        public static int CancelAll(Pawn? pawn)
        {
            if (pawn?.jobs == null || !states.TryGetValue(pawn, out State? state))
            {
                return 0;
            }

            int removed = 0;
            // Remove queued jobs first. Ending the current job can immediately
            // start the next queued job, which would then escape cancellation.
            if (pawn.jobs.jobQueue != null)
            {
                int before = pawn.jobs.jobQueue.Count;
                pawn.jobs.jobQueue.RemoveAll(pawn, job => job != null && state.Jobs.Contains(job));
                removed += before - pawn.jobs.jobQueue.Count;
            }
            if (pawn.jobs.curJob != null && state.Jobs.Contains(pawn.jobs.curJob))
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                removed++;
            }
            states.Remove(pawn);
            return removed;
        }

        public static void Clear(Pawn? pawn)
        {
            if (pawn != null)
            {
                states.Remove(pawn);
                Version++;
            }
        }
    }
}
