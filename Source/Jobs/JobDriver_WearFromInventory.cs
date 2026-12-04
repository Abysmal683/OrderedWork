using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
using OrderedWork.Services;

namespace OrderedWork.Jobs
{
    /// <summary>
    /// Wear an apparel already held in pawn inventory. Vanilla Wear needs a
    /// spawned target; this driver keeps the target in inventory until the job
    /// completes, then transfers it to the worn apparel tracker.
    /// </summary>
    public class JobDriver_WearFromInventory : JobDriver
    {
        private const TargetIndex ApparelInd = TargetIndex.A;
        private const TargetIndex ContainerInd = TargetIndex.B;

        private int duration;
        private int unequipBuffer;

        private Apparel Apparel => (Apparel)job.GetTarget(ApparelInd).Thing;

        private bool StoreReplaced => EquipmentJobDefs.StoresReplaced(job);
        private bool StartedInInventory => EquipmentJobDefs.IsInventoryWear(job);
        private bool FromOutfitStand => EquipmentJobDefs.IsOutfitStandWear(job);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref duration, "duration", 0);
            Scribe_Values.Look(ref unequipBuffer, "unequipBuffer", 0);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            Apparel? target = Apparel;
            if (target == null)
            {
                return false;
            }
            if (StartedInInventory)
            {
                return true;
            }
            if (FromOutfitStand)
            {
                Thing? stand = job.targetB.Thing;
                return stand != null && stand.Spawned
                    && pawn.Reserve(stand, job, 1, -1, null, errorOnFailed);
            }
            return pawn.Reserve(target, job, 1, -1, null, errorOnFailed);
        }

        public override void Notify_Starting()
        {
            base.Notify_Starting();
            if (StartedInInventory)
            {
                // Inventory wear is a stationary action. Do not retain a path
                // from the interrupted job.
                pawn.pather?.StopDead();
            }
            EquipmentDiagnostics.Log("[OrderedWork][WearJob] start " + pawn.LabelShort
                + " source=" + (StartedInInventory ? "inventory"
                    : FromOutfitStand ? "outfitStand" : "ground")
                + " target=" + (Apparel == null ? "null" : Apparel.LabelShort)
                + " id=" + (Apparel == null ? -1 : Apparel.thingIDNumber)
                + " forced=" + job.playerForced
                + " store=" + StoreReplaced);
            if (Apparel == null || !IsTargetAvailable())
            {
                EquipmentDiagnostics.Log("[OrderedWork][WearJob] unavailable at start " + pawn.LabelShort);
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            duration = (int)(Apparel.GetStatValue(StatDefOf.EquipDelay, true) * 60f);
            foreach (Apparel worn in pawn.apparel.WornApparel)
            {
                if (!ApparelUtility.CanWearTogether(Apparel.def, worn.def,
                        pawn.RaceProps.body))
                {
                    duration += (int)(worn.GetStatValue(StatDefOf.EquipDelay, true) * 60f);
                }
            }
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(ApparelInd);
            this.FailOn(() => !IsTargetAvailable());
            if (!StartedInInventory && !FromOutfitStand)
            {
                yield return Toils_Goto.GotoThing(ApparelInd, PathEndMode.ClosestTouch)
                    .FailOnDespawnedNullOrForbidden(ApparelInd);
            }
            else if (FromOutfitStand)
            {
                yield return Toils_Goto.GotoThing(ContainerInd, PathEndMode.InteractionCell)
                    .FailOnDespawnedNullOrForbidden(ContainerInd);
                yield return Toils_General.Do(TakeFromOutfitStand);
            }

            Toil prepare = new Toil();
            prepare.initAction = delegate
            {
                if (!IsTargetAvailable())
                {
                    EndJobWith(JobCondition.Incompletable);
                }
            };
            prepare.tickAction = delegate
            {
                unequipBuffer++;
                TryUnequipSomething();
            };
            prepare.WithProgressBarToilDelay(ApparelInd, false, -0.5f);
            prepare.defaultCompleteMode = ToilCompleteMode.Delay;
            prepare.defaultDuration = duration;
            yield return prepare;

            yield return Toils_General.Do(FinishWear);
        }

        private bool IsTargetAvailable()
        {
            Apparel? target = Apparel;
            if (target == null || target.Destroyed)
            {
                return false;
            }
            if (StartedInInventory)
            {
                return pawn?.inventory?.innerContainer?.Contains(target) == true;
            }
            if (FromOutfitStand)
            {
                return pawn?.inventory?.innerContainer?.Contains(target) == true
                    || (job.targetB.Thing is Building_OutfitStand stand
                        && stand.HeldItems.Any(value => ReferenceEquals(value, target)));
            }
            return target.Spawned && target.Map == pawn?.Map;
        }

        private void TakeFromOutfitStand()
        {
            Apparel? target = Apparel;
            if (target == null || !(job.targetB.Thing is Building_OutfitStand stand)
                || !stand.HeldItems.Any(value => ReferenceEquals(value, target)))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            if (!stand.RemoveApparel(target))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            if (pawn.inventory?.innerContainer?.TryAdd(target) != true)
            {
                MakeRoomForTarget(target);
                if (pawn.inventory?.innerContainer?.TryAdd(target) != true)
                {
                    stand.AddApparel(target);
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
            }
            pawn.pather?.StopDead();
        }
        private void MakeRoomForTarget(Apparel target)
        {
            foreach (Apparel old in pawn.apparel.WornApparel.ToList())
            {
                if (ApparelUtility.CanWearTogether(target.def, old.def,
                    pawn.RaceProps.body))
                {
                    continue;
                }
                if (!job.playerForced && WearEligibility.IsForced(pawn, old))
                {
                    continue;
                }
                ReplaceOldApparel(old);
                if (pawn.jobs?.curJob != job)
                {
                    return;
                }
            }
        }
        private void TryUnequipSomething()
        {
            Apparel target = Apparel;
            if (target == null)
            {
                return;
            }

            List<Apparel> worn = pawn.apparel.WornApparel;
            for (int i = worn.Count - 1; i >= 0; i--)
            {
                Apparel old = worn[i];
                if (ApparelUtility.CanWearTogether(target.def, old.def,
                    pawn.RaceProps.body))
                {
                    continue;
                }

                int delay = (int)(old.GetStatValue(StatDefOf.EquipDelay, true) * 60f);
                if (unequipBuffer >= delay)
                {
                    if (!job.playerForced && WearEligibility.IsForced(pawn, old))
                    {
                        EquipmentDiagnostics.Log("[OrderedWork][WearJob] forced old blocks " + pawn.LabelShort
                            + " old=" + old.LabelShort + " id=" + old.thingIDNumber);
                        EndJobWith(JobCondition.Incompletable);
                        return;
                    }
                    ReplaceOldApparel(old);
                }
                break;
            }
        }

        private void ReplaceOldApparel(Apparel old)
        {
            EquipmentDiagnostics.Log("[OrderedWork][WearJob] replace " + pawn.LabelShort
                + " old=" + old.LabelShort + " id=" + old.thingIDNumber
                + " store=" + StoreReplaced);
            if (job.playerForced && pawn.outfits?.forcedHandler?.IsForced(old) == true)
            {
                pawn.outfits.forcedHandler.SetForced(old, false);
            }
            if (!EquipmentTransferService.StoreOldApparel(pawn, old, StoreReplaced))
            {
                EndJobWith(JobCondition.Incompletable);
            }
        }
        private void FinishWear()
        {
            Apparel target = Apparel;
            if (target == null || !IsTargetAvailable())
            {
                EquipmentDiagnostics.Log("[OrderedWork][WearJob] unavailable at completion " + pawn.LabelShort);
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            if (!WearEligibility.CanWear(pawn, target, job.playerForced))
            {
                EquipmentDiagnostics.Log("[OrderedWork][WearJob] eligibility failed at completion "
                    + pawn.LabelShort + " target=" + target.LabelShort);
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            if (pawn.inventory?.innerContainer?.Contains(target) == true
                && !pawn.inventory.innerContainer.Remove(target))
            {
                EquipmentDiagnostics.Log("[OrderedWork][WearJob] target remove failed " + pawn.LabelShort);
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            pawn.apparel.Wear(target, dropReplacedApparel: !StoreReplaced);
            if (target.Wearer != pawn)
            {
                EquipmentTransferService.ReturnApparel(pawn, target);
                EquipmentDiagnostics.Log("[OrderedWork][WearJob] wear failed " + pawn.LabelShort
                    + " target=" + target.LabelShort);
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            EquipmentDiagnostics.Log("[OrderedWork][WearJob] complete " + pawn.LabelShort
                + " target=" + target.LabelShort + " id=" + target.thingIDNumber
                + " forced=" + job.playerForced);
            if (job.playerForced && pawn.outfits?.forcedHandler != null)
            {
                pawn.outfits.forcedHandler.SetForced(target, true);
            }
        }
    }
}
