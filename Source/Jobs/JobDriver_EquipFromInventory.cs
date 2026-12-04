using System;
using System.Collections.Generic;
using OrderedWork.Services;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Jobs
{
    /// <summary>Equip a weapon already held in pawn inventory without GotoThing.</summary>
    public class JobDriver_EquipFromInventory : JobDriver
    {
        private const TargetIndex WeaponInd = TargetIndex.A;
        private int duration;

        private ThingWithComps Weapon => (ThingWithComps)job.GetTarget(WeaponInd).Thing;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref duration, "duration", 0);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return IsAvailable();
        }

        public override void Notify_Starting()
        {
            base.Notify_Starting();
            // Never call EndJobWith here: StartJob is still assembling the
            // current job, and ending it re-enters TryFindAndStartJob.
            if (!IsAvailable())
            {
                return;
            }
            duration = (int)(Weapon.GetStatValue(StatDefOf.EquipDelay, true) * 60f);
            EquipmentDiagnostics.Log("[OrderedWork][EquipWeapon] start " + pawn.LabelShort
                + " target=" + Weapon.LabelShort + " id=" + Weapon.thingIDNumber);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(WeaponInd);
            this.FailOn(() => !IsAvailable());

            Toil toil = new Toil();
            toil.defaultCompleteMode = ToilCompleteMode.Delay;
            toil.defaultDuration = duration;
            toil.WithProgressBarToilDelay(WeaponInd, false, -0.5f);
            yield return toil;

            yield return Toils_General.Do(FinishEquip);
        }

        private bool IsAvailable()
        {
            return Weapon != null && !Weapon.Destroyed
                && pawn?.inventory?.innerContainer?.Contains(Weapon) == true;
        }

        private void FinishEquip()
        {
            ThingWithComps target = Weapon;
            if (!IsAvailable())
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            if (pawn.equipment?.Primary != null
                && !EquipmentTransferService.StoreCurrentPrimary(
                    pawn, pawn.equipment.Primary))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            if (!pawn.inventory!.innerContainer.Remove(target))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            pawn.equipment!.AddEquipment(target);
            if (job.playerForced)
            {
                PrimaryEquipmentPolicy.TryLockManualEquip(pawn, target);
                PrimaryEquipmentPolicy.ShowManualLockMessage(pawn, target);
            }
            EquipmentDiagnostics.Log("[OrderedWork][EquipWeapon] " + pawn.LabelShort
                + " equipped " + target.LabelShort);
        }
    }
}
