using HarmonyLib;
using OrderedWork.Services;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Harmony
{
    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.StartJob))]
    internal static class EquipmentPreWorkPatch
    {
        internal static readonly AccessTools.FieldRef<Pawn_JobTracker, Pawn> PawnRef =
            AccessTools.FieldRefAccess<Pawn_JobTracker, Pawn>("pawn");

        [HarmonyPrefix]
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Pawn_JobTracker __instance, Job newJob, bool fromQueue)
        {
            if (__instance == null || newJob == null)
            {
                return true;
            }

            return !EquipmentPreWorkService.TryPrepare(
                PawnRef(__instance), newJob, fromQueue);
        }
    }

    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.StartJob))]
    internal static class EquipmentGroundEquipStartPatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(Pawn_JobTracker __instance, Job newJob)
        {
            if (newJob == null || newJob.def != JobDefOf.Equip
                || newJob.count == EquipmentJobFactory.AutonomousEquipCount
                || newJob.targetA.Thing is not ThingWithComps weapon)
            {
                return;
            }
            Pawn? pawn = __instance != null
                ? EquipmentPreWorkPatch.PawnRef(__instance) : null;
            if (pawn == null)
            {
                return;
            }
            ThingWithComps? old = pawn.equipment?.Primary;
            if (old != null && !ReferenceEquals(old, weapon))
            {
                EquipmentTransferService.StoreCurrentPrimary(pawn, old);
            }
            if (PrimaryEquipmentPolicy.TryLockManualEquip(pawn, weapon))
            {
                PrimaryEquipmentPolicy.ShowManualLockMessage(pawn, weapon);
            }
        }
    }

    [HarmonyPatch(typeof(JobDriver_Equip), nameof(JobDriver_Equip.Notify_Starting))]
    internal static class EquipmentDriverManualLockPatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(JobDriver_Equip __instance)
        {
            Pawn? pawn = __instance?.pawn;
            Job? job = __instance?.job;
            if (pawn == null || job == null
                || job.count == EquipmentJobFactory.AutonomousEquipCount
                || job.targetA.Thing is not ThingWithComps weapon)
            {
                return;
            }
            ThingWithComps? old = pawn.equipment?.Primary;
            if (old != null && !ReferenceEquals(old, weapon))
            {
                EquipmentTransferService.StoreCurrentPrimary(pawn, old);
            }
            if (PrimaryEquipmentPolicy.TryLockManualEquip(pawn, weapon))
            {
                PrimaryEquipmentPolicy.ShowManualLockMessage(pawn, weapon);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.Notify_ApparelChanged))]
    internal static class EquipmentApparelChangedPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            EquipmentDressTracker.NotifyApparelChanged();
        }
    }

    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.EndCurrentJob))]
    internal static class EquipmentDressCancellationPatch
    {
        [HarmonyPrefix]
        private static void Prefix(Pawn_JobTracker __instance, out Job? __state)
        {
            __state = __instance?.curJob;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Pawn_JobTracker __instance, JobCondition condition, Job? __state)
        {
            Pawn? pawn = __instance != null ? EquipmentPreWorkPatch.PawnRef(__instance) : null;
            if (pawn == null || __state == null)
            {
                return;
            }

            bool interrupted = condition == JobCondition.InterruptForced
                || condition == JobCondition.InterruptOptional;
            if (EquipmentDressTracker.IsTracked(pawn, __state))
            {
                if (!interrupted && condition != JobCondition.Succeeded)
                {
                    // A dress job that ended on its own (reservation failure,
                    // incompletable) must back off before the plan is rebuilt.
                    EquipmentPreWorkService.NoteDressFailed(pawn, __state, condition);
                    pawn.MapHeld?.reservationManager?.ReleaseClaimedBy(pawn, __state);
                }
                if (interrupted)
                {
                    int removed = EquipmentJobScheduler.CancelQueued(pawn);
                    OrderedWorkMod.DebugLog("Dress process cancelled for " + pawn.LabelShort
                        + ": removed " + removed + " queued dress job(s); original work remains queued.",
                        OrderedWorkLogCategory.Equipment);
                    return;
                }
            }

            EquipmentDressTracker.Unregister(pawn, __state);
        }
    }
}
