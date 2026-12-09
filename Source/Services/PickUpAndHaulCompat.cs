using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>
    /// Optional bridge to Pick Up and Haul Continued. It marks inventory items as
    /// PUAH-hauled and lets PUAH queue its own unload job. No assembly reference.
    /// </summary>
    internal static class PickUpAndHaulCompat
    {
        private static bool initialized;
        private static Type? compType;
        private static Type? checkerType;
        private static MethodInfo? registerHauledItem;
        private static MethodInfo? checkUnload;

        internal static bool IsAvailable
        {
            get
            {
                Initialize();
                return compType != null && registerHauledItem != null
                    && checkerType != null && checkUnload != null;
            }
        }

        internal static bool IsAvailableFor(Pawn pawn)
        {
            Initialize();
            return pawn?.AllComps != null && compType != null
                && pawn.AllComps.Any(value =>
                    value != null && compType.IsInstanceOfType(value));
        }

        internal static bool TryMarkItems(Pawn pawn,
            IReadOnlyList<Thing> items)
        {
            Initialize();
            if (pawn == null || items == null || items.Count == 0
                || compType == null || registerHauledItem == null)
            {
                return false;
            }
            try
            {
                ThingComp? comp = pawn.AllComps?.FirstOrDefault(value =>
                    value != null && compType.IsInstanceOfType(value));
                if (comp == null)
                {
                    return false;
                }
                foreach (Thing item in items)
                {
                    if (item != null)
                    {
                        registerHauledItem.Invoke(comp, new object[] { item });
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static bool TryQueueUnload(Pawn pawn)
        {
            Initialize();
            if (pawn == null || checkerType == null || checkUnload == null)
            {
                return false;
            }
            try
            {
                checkUnload.Invoke(null, new object[] { pawn, false });
                return true;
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
                compType = assembly.GetType("PickUpAndHaul.CompHauledToInventory", false);
                checkerType = assembly.GetType("PickUpAndHaul.PawnUnloadChecker", false);
                if (compType == null || checkerType == null)
                {
                    continue;
                }
                registerHauledItem = compType.GetMethod("RegisterHauledItem",
                    BindingFlags.Public | BindingFlags.NonPublic
                    | BindingFlags.Instance);
                checkUnload = checkerType.GetMethod(
                    "CheckIfPawnShouldUnloadInventory",
                    BindingFlags.Public | BindingFlags.NonPublic
                    | BindingFlags.Static);
                if (registerHauledItem != null && checkUnload != null)
                {
                    return;
                }
            }
            compType = null;
            checkerType = null;
            registerHauledItem = null;
            checkUnload = null;
        }
    }
}
