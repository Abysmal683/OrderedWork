using RimWorld;
using Verse;

namespace OrderedWork.Jobs
{
    public static class WearEligibility
    {
        public static bool CanWear(Pawn pawn, Apparel apparel, bool playerForced)
        {
            if (pawn?.apparel == null || apparel?.def == null || apparel.Destroyed
                || apparel.Wearer != null || !ApparelUtility.HasPartsToWear(pawn, apparel.def))
            {
                return false;
            }

            ApparelProperties props = apparel.def.apparel;
            if (props.developmentalStageFilter != DevelopmentalStage.None
                && (props.developmentalStageFilter & pawn.DevelopmentalStage) == 0)
            {
                return false;
            }
            if (props.gender != Gender.None && props.gender != pawn.gender)
            {
                return false;
            }

            CompBiocodable? biocode = apparel.TryGetComp<CompBiocodable>();
            if (biocode != null && biocode.Biocoded && biocode.CodedPawn != pawn)
            {
                return false;
            }

            foreach (Apparel worn in pawn.apparel.WornApparel)
            {
                if (ApparelUtility.CanWearTogether(apparel.def, worn.def, pawn.RaceProps.body))
                {
                    continue;
                }
                if (!playerForced && IsForced(pawn, worn))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsForced(Pawn pawn, Apparel apparel)
        {
            if (pawn?.outfits?.forcedHandler == null || apparel == null)
            {
                return false;
            }
            return pawn.outfits.forcedHandler.IsForced(apparel)
                || pawn.outfits.forcedHandler.ForcedApparel?.Contains(apparel) == true;
        }
    }
}