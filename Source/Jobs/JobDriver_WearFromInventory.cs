using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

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

        private int duration;
        private int unequipBuffer;

        private Apparel Apparel => (Apparel)job.GetTarget(ApparelInd).Thing;

        private bool StoreReplaced => EquipmentJobDefs.StoresReplaced(job);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref duration, "duration", 0);
            Scribe_Values.Look(ref unequipBuffer, "unequipBuffer", 0);
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return Apparel != null;
        }

        public override void Notify_Starting()
        {
            base.Notify_Starting();
            if (Apparel == null || !IsTargetAvailable())
            {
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
            return pawn?.inventory?.innerContainer != null
                && Apparel != null
                && !Apparel.Destroyed
                && pawn.inventory.innerContainer.Contains(Apparel);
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
            if (StoreReplaced)
            {
                pawn.apparel.Remove(old);
                if (pawn.inventory.innerContainer.TryAdd(old))
                {
                    return;
                }
                if (pawn.MapHeld != null
                    && GenPlace.TryPlaceThing(old, pawn.PositionHeld, pawn.MapHeld,
                        ThingPlaceMode.Near))
                {
                    ForbidUtility.SetForbidden(old, false, false);
                    return;
                }
                pawn.inventory.innerContainer.TryAdd(old);
                return;
            }

            bool forbid = pawn.Faction != null && pawn.Faction.HostileTo(Faction.OfPlayer);
            if (!pawn.apparel.TryDrop(old, out _, pawn.PositionHeld, forbid))
            {
                Log.Error("[Ordered Work] Could not drop replaced apparel " + old);
            }
        }

        private void FinishWear()
        {
            Apparel target = Apparel;
            if (target == null || !IsTargetAvailable())
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            if (!WearEligibility.CanWear(pawn, target, job.playerForced))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            if (!pawn.inventory.innerContainer.Remove(target))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            pawn.apparel.Wear(target, dropReplacedApparel: !StoreReplaced);
            if (target.Wearer != pawn)
            {
                pawn.inventory.innerContainer.TryAdd(target);
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            if (job.playerForced && pawn.outfits?.forcedHandler != null)
            {
                pawn.outfits.forcedHandler.SetForced(target, true);
            }
        }
    }
}