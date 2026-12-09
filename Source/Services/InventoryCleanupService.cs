using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Data;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>
    /// Releases inventory rows that the current equipment plan does not require.
    /// PUAH receives marked items when installed; otherwise a small job drops
    /// selected stacks at one destination.
    /// </summary>
    internal static class InventoryCleanupService
    {
        internal static List<Job> BuildJobs(Pawn pawn, EquipmentPlan plan,
            IReadOnlyList<EquipmentSet> activeSets, WorkTypeDef? activeWork,
            PathCostCache? costs = null)
        {
            List<Job> result = new List<Job>();
            if (!CanRun(pawn) || plan == null
                || pawn.inventory?.innerContainer == null)
            {
                return result;
            }
            if (plan.InventoryEntries.Count == 0
                && string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                && plan.Selections.Count == 0)
            {
                return result;
            }

            HashSet<string> required = new HashSet<string>(StringComparer.Ordinal);
            foreach (InventoryPlanEntry entry in plan.InventoryEntries)
            {
                if (entry.Target > 0)
                {
                    required.Add(entry.DefName);
                }
            }
            foreach (EquipmentSelection selection in plan.Selections)
            {
                if (!string.IsNullOrWhiteSpace(selection.DefName))
                {
                    required.Add(selection.DefName);
                }
            }
            foreach (string defName in plan.PrimaryEquipmentAlternatives
                ?? new List<string>())
            {
                required.Add(defName);
            }
            if (!string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName))
            {
                required.Add(plan.PrimaryEquipmentDefName);
            }

            HashSet<string> workTypeSources = new HashSet<string>(
                activeSets
                    .Where(set => set != null
                        && set.Role == EquipmentSetRole.WorkType)
                    .Select(set => set.Id),
                StringComparer.Ordinal);
            HashSet<string> workTypeDefs = new HashSet<string>(
                plan.InventorySourceSets
                    .Where(pair => pair.Value != null
                        && pair.Value.Any(workTypeSources.Contains))
                    .Select(pair => pair.Key),
                StringComparer.Ordinal);

            List<Thing> items = pawn.inventory.innerContainer
                .Where(thing => thing != null && thing.def != null
                    && !required.Contains(thing.def.defName))
                .ToList();
            if (items.Count == 0)
            {
                return result;
            }

            if (PickUpAndHaulCompat.TryMarkForUnload(pawn, items))
            {
                EquipmentDiagnostics.Log("[InventoryCleanup] pawn="
                    + pawn.LabelShort + " mode=PUAH items=" + items.Count);
                return result;
            }

            Thing? anchor = workTypeDefs.Count > 0
                ? DressingAnchorService.FindNearestAnchor(pawn, activeWork)
                : null;
            Dictionary<IntVec3, List<Thing>> groups =
                new Dictionary<IntVec3, List<Thing>>();
            foreach (Thing item in items)
            {
                bool workTypeItem = workTypeDefs.Contains(item.def.defName);
                IntVec3 destination = workTypeItem && anchor != null
                    ? (anchor.InteractionCell.IsValid
                        ? anchor.InteractionCell : anchor.Position)
                    : pawn.Position;
                if (!groups.TryGetValue(destination, out List<Thing>? group))
                {
                    group = new List<Thing>();
                    groups[destination] = group;
                }
                group.Add(item);
            }
            foreach (KeyValuePair<IntVec3, List<Thing>> group in groups)
            {
                result.Add(EquipmentJobFactory.CleanInventory(group.Key,
                    group.Value));
            }
            EquipmentDiagnostics.Log("[InventoryCleanup] pawn=" + pawn.LabelShort
                + " mode=OrderedWork items=" + items.Count
                + " destinations=" + groups.Count
                + " workTypeItems=" + items.Count(item =>
                    workTypeDefs.Contains(item.def.defName)));
            return result;
        }

        private static bool CanRun(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.Drafted
                || pawn.InMentalState || pawn.jobs?.jobQueue == null)
            {
                return false;
            }
            if (pawn.jobs.curJob?.playerForced == true
                || pawn.jobs.jobQueue.AnyPlayerForced)
            {
                return false;
            }
            if (pawn.jobs.curJob != null
                && pawn.jobs.curJob.workGiverDef != null)
            {
                return false;
            }
            foreach (QueuedJob queued in pawn.jobs.jobQueue)
            {
                if (queued?.job?.workGiverDef != null)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
