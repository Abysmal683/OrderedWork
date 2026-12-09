using System;
using System.Collections.Generic;
using OrderedWork.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    internal static class EquipmentInventoryPlanner
    {
        internal static void AddInventoryJobs(Pawn pawn, EquipmentPlan plan,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            if (pawn.Drafted || pawn.inventory?.innerContainer == null
                || plan.InventoryEntries.Count == 0)
            {
                return;
            }

            foreach (InventoryPlanEntry entry in plan.InventoryEntries)
            {
                if (entry.Target <= 0
                    || (string.Equals(plan.PrimaryEquipmentDefName, entry.DefName,
                            StringComparison.Ordinal) && entry.Target <= 1)) continue;
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(entry.DefName);
                if (def == null) continue;
                int current = pawn.inventory.innerContainer.TotalStackCountOfDef(def)
                    + entry.Equipped;
                int remaining = entry.Target - current;
                if (remaining <= 0) continue;

                List<Thing> found = EquipmentStockService.FindMapItemsForInventory(
                    pawn, def, searchRadiusOverride, wholeMap, pathCosts);
                if (EquipmentDiagnostics.Enabled)
                {
                    EquipmentDiagnostics.Log("[InventoryPlan] pawn="
                        + pawn.LabelShort + " def=" + def.defName
                        + " target=" + entry.Target + " current=" + current
                        + " remaining=" + remaining
                        + " candidates=" + found.Count);
                }
                foreach (Thing thing in found)
                {
                    if (remaining <= 0) break;
                    int count = Math.Min(remaining, thing.stackCount);
                    if (count <= 0
                        || !pawn.inventory.innerContainer.CanAcceptAnyOf(thing, true))
                    {
                        continue;
                    }
                    jobs.Add(EquipmentJobFactory.TakeStack(thing, count));
                    remaining -= count;
                }
            }
        }
    }
}
