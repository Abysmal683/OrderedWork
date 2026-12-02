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
            return Weapon != null;
        }

        public override void Notify_Starting()
        {
            base.Notify_Starting();
            if (!IsAvailable())
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            duration = (int)(Weapon.GetStatValue(StatDefOf.EquipDelay, true) * 60f);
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

            ThingWithComps? current = pawn.equipment?.Primary;
            if (current != null)
            {
                pawn.equipment!.Remove(current);
                if (current.Spawned)
                {
                    current.DeSpawn();
                }
                bool stored = pawn.inventory!.innerContainer.TryAdd(current);
                if (!stored && pawn.MapHeld != null)
                {
                    stored = GenPlace.TryPlaceThing(current, pawn.PositionHeld,
                        pawn.MapHeld, ThingPlaceMode.Near);
                }
                if (!stored)
                {
                    // Never lose the old weapon in a full caravan inventory.
                    pawn.equipment.AddEquipment(current);
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
            }

            if (!pawn.inventory!.innerContainer.Remove(target))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            pawn.equipment!.AddEquipment(target);
            Log.Message("[OrderedWork][EquipWeapon] " + pawn.LabelShort
                + " equipped " + target.LabelShort);
        }
    }
}
