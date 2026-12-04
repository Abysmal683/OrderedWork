using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace OrderedWork.Jobs
{
    internal sealed class JobDriver_TakeFromContainer : JobDriver
    {
        private const TargetIndex ThingInd = TargetIndex.A;
        private const TargetIndex ContainerInd = TargetIndex.B;

        private Thing TargetThing => job.targetA.Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            Thing? container = job.targetB.Thing;
            return container != null && container.Spawned
                && pawn.Reserve(container, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(ContainerInd);
            yield return Toils_Goto.GotoThing(ContainerInd, PathEndMode.InteractionCell)
                .FailOnDespawnedNullOrForbidden(ContainerInd);
            Toil take = Toils_General.Do(Take);
            yield return take;
        }

        private void Take()
        {
            Thing target = TargetThing;
            if (target == null || !(job.targetB.Thing is IThingHolder holder))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            ThingOwner owner = holder.GetDirectlyHeldThings();
            if (owner == null || !owner.Contains(target))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            int count = Mathf.Clamp(job.count, 1, target.stackCount);
            Thing taken = count >= target.stackCount ? target : target.SplitOff(count);
            if (ReferenceEquals(taken, target))
            {
                owner.Remove(target);
            }
            if (pawn.inventory?.innerContainer?.TryAdd(taken) != true)
            {
                if (!ReferenceEquals(taken, target) && owner.Contains(target))
                {
                    target.TryAbsorbStack(taken, true);
                }
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            pawn.pather?.StopDead();
        }
    }
}
