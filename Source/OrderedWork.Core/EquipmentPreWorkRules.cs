using System;
using System.Collections.Generic;

namespace OrderedWork.Core
{
    /// <summary>
    /// Pure gate for the pre-work equipment hook. It uses def names only so the
    /// decision stays testable without RimWorld types.
    /// </summary>
    public static class EquipmentPreWorkRules
    {
        private static readonly HashSet<string> excludedJobDefs = new HashSet<string>(
            new[]
            {
                "Wear",
                "Equip",
                "TakeInventory",
                "Ingest",
                "LayDown",
                "Goto",
                "Wait",
                "Idle",
                "Flee",
                "AttackMelee",
                "UseVerbOnThing"
            },
            StringComparer.Ordinal);

        public static bool ShouldPrepare(string? workGiverDefName, string? jobDefName, bool playerForced, bool fromQueue, bool emergency)
        {
            if (playerForced)
            {
                return false;
            }

            // Vanilla flags life-at-stake givers with WorkGiverDef.emergency (the
            // "(E)" shown in the Work tab): firefighting, urgent tending,
            // emergency treatment. Dressing must never delay those, so the
            // protocol does not start for them. Combat is unrelated: no combat
            // giver carries this flag.
            if (emergency)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(workGiverDefName)
                || string.IsNullOrWhiteSpace(jobDefName)
                || excludedJobDefs.Contains(jobDefName))
            {
                return false;
            }

            return true;
        }
    }
}
