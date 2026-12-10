using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using OrderedWork.Config;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Jobs;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>
    /// B4.1/B4.2 basic idle autonomy. Runs on a hash interval, never per frame,
    /// never interrupts current work and always uses the existing plan planner.
    /// </summary>
    internal static class EquipmentAutonomyService
    {
        private const int TickInterval = 180;
        private const int ForcedCooldownTicks = 600;
        private const int SuccessCooldownTicks = 600;
        private const int FailureCooldownTicks = 1200;

        private sealed class AutonomyState
        {
            public int NextAllowedTick;
        }

        private static readonly ConditionalWeakTable<Pawn, AutonomyState> states =
            new ConditionalWeakTable<Pawn, AutonomyState>();

        internal static void Tick(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null
                || !pawn.IsHashIntervalTick(TickInterval))
            {
                return;
            }
            if (OrderedWorkMod.Settings == null
                || !OrderedWorkMod.Settings.equipmentEnabled)
            {
                return;
            }

            AutonomyState state = states.GetOrCreateValue(pawn);
            int now = Find.TickManager.TicksGame;
            bool forced = (pawn.jobs?.curJob?.playerForced == true)
                || (pawn.jobs?.jobQueue != null
                    && pawn.jobs.jobQueue.AnyPlayerForced);
            if (forced)
            {
                state.NextAllowedTick = now + ForcedCooldownTicks;
                EquipmentDiagnostics.Log("[OrderedWork][Autonomy] wait "
                    + pawn.LabelShort + ": player-forced work active");
                return;
            }
            if (state.NextAllowedTick > now)
            {
                return;
            }

            string? skip = SkipReason(pawn);
            if (skip != null)
            {
                EquipmentDiagnostics.Log("[OrderedWork][Autonomy] skip "
                    + pawn.LabelShort + ": " + skip);
                return;
            }

            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            if (entry == null
                || !EquipmentActionAvailability.HasAssignedSet(pawn, entry))
            {
                return;
            }

            try
            {
                EquipmentCatalogSnapshot catalog = EquipmentCatalogBuilder.Build(pawn);
                List<EquipmentSet> sets = EquipmentSetStore.LoadCached();
                EquipmentPlan plan;
                List<Job> jobs = EquipmentExecutionService.BuildDressJobs(
                    pawn, entry, catalog, sets, null, null,
                    wholeMap: OrderedWorkMod.Settings?.equipmentIdleWholeMap == true,
                    storeReplaced: false,
                    out plan);
                jobs.AddRange(InventoryCleanupService.BuildJobs(pawn, plan, sets,
                    null, dressJobs: jobs));
                if (jobs.Count == 0)
                {
                    PickUpAndHaulCompat.TryQueueUnload(pawn);
                    state.NextAllowedTick = now + FailureCooldownTicks;
                    EquipmentDiagnostics.Log("[OrderedWork][Autonomy] idle "
                        + pawn.LabelShort + ": no jobs, retry in "
                        + FailureCooldownTicks + " ticks");
                    return;
                }

                EquipmentDressTracker.Register(pawn, jobs, manual: false);
                EquipmentJobScheduler.EnqueueAutonomous(pawn, jobs);
                PickUpAndHaulCompat.TryQueueUnload(pawn);
                state.NextAllowedTick = now + SuccessCooldownTicks;
                EquipmentDiagnostics.Log("[OrderedWork][Autonomy] queued "
                    + jobs.Count + " job(s) for " + pawn.LabelShort
                    + ", plan selections=" + plan.Selections.Count);
            }
            catch (Exception exception)
            {
                state.NextAllowedTick = now + FailureCooldownTicks;
                Log.ErrorOnce("[Ordered Work] Autonomous equipment failed: "
                    + exception, 817250);
            }
        }

        private static string? SkipReason(Pawn pawn)
        {
            if (!pawn.IsColonistPlayerControlled) return "not-player-colonist";
            if (pawn.Dead) return "dead";
            if (pawn.Downed) return "downed";
            if (pawn.Drafted) return "drafted";
            if (pawn.InMentalState) return "mental";
            if (pawn.jobs?.jobQueue == null) return "no-job-queue";
            bool workQueued = false;
            foreach (QueuedJob queued in pawn.jobs.jobQueue)
            {
                if (queued?.job?.workGiverDef != null)
                {
                    workQueued = true;
                    break;
                }
            }
            if (workQueued) return "work-queued";
            if (EquipmentDressTracker.HasQueued(pawn)) return "equipment-queued";
            if (pawn.jobs.curJob != null
                && EquipmentDressTracker.IsTracked(pawn, pawn.jobs.curJob))
            {
                return "equipment-current";
            }
            if (pawn.jobs.curJob?.workGiverDef != null)
            {
                // Autonomy must not replace a work tool with the idle/tag
                // primary between individual work actions.
                return "work-active";
            }
            return null;
        }
    }
}
