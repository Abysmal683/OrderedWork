using System;
using System.Reflection;
using RimWorld;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>
    /// Optional bridge to Dreadarm.SimpleSidearms.Api.V1. No assembly reference,
    /// no hard dependency: if the API is absent every query is false.
    /// </summary>
    internal static class SimpleSidearmsCompat
    {
        private static bool initialized;
        private static Type? apiType;
        private static MethodInfo? hasExplicitIntent;
        private static MethodInfo? isCarrier;

        internal static bool HasExplicitWeaponIntent(Pawn pawn)
        {
            Initialize();
            return InvokeBool(hasExplicitIntent, pawn);
        }

        internal static bool IsCarrier(Pawn pawn)
        {
            Initialize();
            return InvokeBool(isCarrier, pawn);
        }

        internal static bool ShouldDeferNonTool(Pawn pawn, string? defName)
        {
            if (OrderedWorkMod.Settings?.equipmentDeferWeaponsToSidearms != true
                || string.IsNullOrWhiteSpace(defName)
                || !IsCarrier(pawn))
            {
                return false;
            }
            ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return def != null && (def.tools == null || def.tools.Count == 0);
        }

        private static bool InvokeBool(MethodInfo? method, Pawn pawn)
        {
            if (method == null || pawn == null || Current.Game == null)
            {
                return false;
            }
            try
            {
                return method.Invoke(null, new object[] { pawn }) is bool value
                    && value;
            }
            catch
            {
                return false;
            }
        }

        private static void Initialize()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type? candidate = assembly.GetType(
                    "Dreadarm.SimpleSidearms.Api.V1", false);
                if (candidate == null)
                {
                    continue;
                }
                apiType = candidate;
                hasExplicitIntent = candidate.GetMethod(
                    "HasExplicitWeaponIntent",
                    BindingFlags.Public | BindingFlags.Static);
                isCarrier = candidate.GetMethod(
                    "IsSidearmCarrier",
                    BindingFlags.Public | BindingFlags.Static);
                break;
            }
        }
    }
}
