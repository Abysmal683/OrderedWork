using HarmonyLib;
using RimWorld;
using Verse;

namespace OrderedWork.Harmony
{
    /// <summary>
    /// Optional compatibility: vanilla skips hunters without a ranged weapon.
    /// When enabled, a designated hunt can still start with melee/unarmed so
    /// pre-work can equip the WorkType hunting weapon.
    /// </summary>
    [HarmonyPatch(typeof(WorkGiver_HunterHunt),
        nameof(WorkGiver_HunterHunt.ShouldSkip))]
    internal static class HuntingMeleePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn pawn, bool forced, ref bool __result)
        {
            if (!__result
                || OrderedWorkMod.Settings?.allowMeleeUnarmedHunting != true
                || pawn?.Map == null
                || pawn.WorkTagIsDisabled(WorkTags.Hunting))
            {
                return;
            }
            if (!pawn.Map.designationManager.AnySpawnedDesignationOfDef(
                DesignationDefOf.Hunt))
            {
                return;
            }
            if (HasRangedWeapon(pawn))
            {
                return;
            }
            __result = false;
        }

        private static bool HasRangedWeapon(Pawn pawn)
        {
            return pawn.equipment?.Primary?.def?.IsRangedWeapon == true;
        }
    }
}
