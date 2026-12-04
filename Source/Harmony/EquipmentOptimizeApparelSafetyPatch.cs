using System;
using System.Linq;
using RimWorld;
using Verse;

namespace OrderedWork.Harmony
{
    /// <summary>
    /// Compatibility guard for apparel queries that can contain a book or
    /// corpse in modded/loadout setups. The prefix skips the common inventory
    /// path; the narrow finalizer catches the vanilla cast if the offender
    /// comes from a haul source or another query list.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(JobGiver_OptimizeApparel), "TryGiveJob")]
    internal static class EquipmentOptimizeApparelSafetyPatch
    {
        [HarmonyLib.HarmonyPrefix]
        private static bool Prefix(Pawn pawn)
        {
            return pawn?.inventory?.innerContainer == null
                || !pawn.inventory.innerContainer.Any(value =>
                    value is Book || value is Corpse);
        }

        [HarmonyLib.HarmonyFinalizer]
        private static Exception? Finalizer(Exception? __exception)
        {
            return __exception is InvalidCastException
                && __exception.Message.Contains("RimWorld.Apparel")
                    ? null
                    : __exception;
        }
    }
}