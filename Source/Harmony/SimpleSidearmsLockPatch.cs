using System;
using System.Reflection;
using HarmonyLib;
using OrderedWork.Data;
using OrderedWork.Services;
using RimWorld;
using Verse;

namespace OrderedWork.Harmony
{
    /// <summary>
    /// Optional compatibility guard: while the player has an explicit manual
    /// primary lock, Simple Sidearms must not silently replace it and drop the
    /// locked weapon. Manual sidearm commands remain available.
    /// </summary>
    [HarmonyPatch]
    internal static class SimpleSidearmsLockPatch
    {
        private const string GiverTypeName =
            "Dreadarm.SimpleSidearms.Rimworld.JobGiver_QuicklySwitchWeapons";

        private static Type? GiverType() => AccessTools.TypeByName(GiverTypeName);

        private static bool Prepare()
        {
            Type? type = GiverType();
            return type != null
                && (AccessTools.Method(type, "TryGiveJobStatic", new[] { typeof(Pawn) }) != null
                    || AccessTools.Method(type, "TryGiveJob", new[] { typeof(Pawn) }) != null);
        }

        private static MethodBase TargetMethod()
        {
            Type? type = GiverType();
            return AccessTools.Method(type, "TryGiveJobStatic", new[] { typeof(Pawn) })
                ?? AccessTools.Method(type, "TryGiveJob", new[] { typeof(Pawn) });
        }

        [HarmonyPrefix]
        private static bool Prefix(Pawn pawn)
        {
            if (pawn == null)
            {
                return true;
            }
            if (SimpleSidearmsCompat.ShouldYieldPrimaryToSidearms(pawn))
            {
                // Sidearms owns the hand while compatibility is enabled, even
                // when Ordered Work still displays a primary requirement.
                return true;
            }
            PawnWorkOrder? entry = OrderedWorkGameComponent.GetOrCreate()?.GetEntry(pawn);
            string? locked = PrimaryEquipmentPolicy.LockedDefName(entry);
            if (locked == null)
            {
                return true;
            }
            OrderedWorkMod.DebugLog("[OrderedWork][SidearmLock] skip auto switch pawn="
                + pawn.LabelShort + " current=" + (pawn.equipment?.Primary?.def?.defName ?? "-")
                + " locked=" + locked, OrderedWorkLogCategory.Equipment);
            return false;
        }
    }
}