using System.Collections.Generic;
using System.Linq;
using OrderedWork.Services;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Jobs
{
    /// <summary>Deferred remove/store-all-worn intent.</summary>
    public class JobDriver_RemoveAllWornIntent : JobDriver
    {
        private bool Store => job.def == EquipmentJobDefs.RemoveAllWornStore;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            yield return Toils_General.Do(ExecuteIntent);
        }

        private void ExecuteIntent()
        {
            List<Apparel> worn = pawn.apparel?.WornApparel?
                .Where(value => value != null).ToList() ?? new List<Apparel>();
            for (int i = worn.Count - 1; i >= 0; i--)
            {
                Apparel apparel = worn[i];
                if (pawn.outfits?.forcedHandler?.IsForced(apparel) == true)
                {
                    pawn.outfits.forcedHandler.SetForced(apparel, false);
                }
                EquipmentExecutionService.RemoveWornApparel(
                    pawn, apparel, Store, prioritize: false, enqueueFirst: true);
            }
            EquipmentDiagnostics.Log("[OrderedWork][RemoveAllWorn] " + pawn.LabelShort
                + " replanned " + worn.Count + " removal(s).");
            EndJobWith(JobCondition.Succeeded);
        }
    }
}
