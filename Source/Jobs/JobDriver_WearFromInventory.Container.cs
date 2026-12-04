using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Jobs
{
    public partial class JobDriver_WearFromInventory
    {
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
    }
}
