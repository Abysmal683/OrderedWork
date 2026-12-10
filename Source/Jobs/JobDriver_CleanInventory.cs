using System.Collections.Generic;
using OrderedWork.Services;
using Verse;
using Verse.AI;

namespace OrderedWork.Jobs
{
    /// <summary>
    /// Walks to one cleanup destination and drops the selected inventory stacks
    /// there. Items that are no longer in inventory are skipped.
    /// </summary>
    internal sealed class JobDriver_CleanInventory : JobDriver
    {
        private const TargetIndex DestinationInd = TargetIndex.A;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (!job.targetA.IsValid
                || !pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed))
            {
                return false;
            }
            return !job.targetB.IsValid
                || pawn.Reserve(job.targetB, job, 1, -1, null, errorOnFailed);
        }

        public override void Notify_Starting()
        {
            base.Notify_Starting();
            if (pawn != null)
            {
                InventoryCleanupService.Revalidate(job, pawn);
            }
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            yield return Toils_Goto.GotoCell(DestinationInd, PathEndMode.OnCell);
            yield return Toils_General.Do(DropSelected);
        }

        private void DropSelected()
        {
            List<LocalTargetInfo>? targets = job.targetQueueA;
            if (targets == null || pawn.inventory?.innerContainer == null)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            foreach (LocalTargetInfo target in targets)
            {
                Thing thing = target.Thing;
                if (thing == null || thing.Destroyed
                    || !pawn.inventory.innerContainer.Contains(thing))
                {
                    continue;
                }
                if (job.targetB.Thing is IThingHolder holder)
                {
                    ThingOwner? destination = holder.GetDirectlyHeldThings();
                    if (destination != null
                        && pawn.inventory.innerContainer.TryTransferToContainer(
                            thing, destination, false))
                    {
                        continue;
                    }
                }
                if (!pawn.inventory.innerContainer.TryDrop(thing,
                    job.targetA.Cell, pawn.Map, ThingPlaceMode.Direct,
                    out _, null, null, false))
                {
                    pawn.inventory.innerContainer.TryDrop(thing,
                        job.targetA.Cell, pawn.Map, ThingPlaceMode.Near,
                        out _, null, null, false);
                }
            }
        }
    }
}
