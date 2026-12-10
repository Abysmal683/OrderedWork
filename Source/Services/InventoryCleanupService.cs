using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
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
        private sealed class Throttle
        {
            public int NextAttemptTick;
        }

        private static readonly ConditionalWeakTable<Pawn, Throttle> throttles =
            new ConditionalWeakTable<Pawn, Throttle>();
        private const int CleanupCooldownTicks = 2500;
        private const int MaxCleanupItemsPerPass = 16;

        private sealed class RequiredDefs
        {
            public HashSet<string> Defs = new HashSet<string>(StringComparer.Ordinal);
        }

        private static readonly ConditionalWeakTable<Job, RequiredDefs> requiredByJob =
            new ConditionalWeakTable<Job, RequiredDefs>();

        internal static List<Job> BuildJobs(Pawn pawn, EquipmentPlan plan,
            IReadOnlyList<EquipmentSet> activeSets, WorkTypeDef? activeWork,
            PathCostCache? costs = null, bool ignoreBusy = false,
            IReadOnlyList<Job>? dressJobs = null)
        {
            List<Job> result = new List<Job>();
            if (!CanRun(pawn, ignoreBusy) || plan == null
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

            HashSet<string> required = RequiredDefsFor(plan);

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
            if (PickUpAndHaulCompat.TryMarkItems(pawn, items))
            {
                MarkAttempt(pawn);
                EquipmentDiagnostics.Log("[InventoryCleanup] pawn="
                    + pawn.LabelShort + " mode=PUAH items=" + items.Count);
                return result;
            }

            // Only target worn pieces that have a queued removal job. Without
            // that condition an unreplaced worn item would be retried forever.
            if (pawn.apparel?.WornApparel != null && dressJobs != null)
            {
                foreach (Apparel worn in pawn.apparel.WornApparel)
                {
                    if (worn?.def != null && !required.Contains(worn.def.defName)
                        && HasRemovalJob(dressJobs, worn))
                    {
                        items.Add(worn);
                    }
                }
            }
            if (items.Count == 0)
            {
                return result;
            }
            if (items.Count > MaxCleanupItemsPerPass)
            {
                items = items.Take(MaxCleanupItemsPerPass).ToList();
            }
            MarkAttempt(pawn);

            Thing? workAnchor = workTypeDefs.Count > 0
                ? DressingAnchorService.FindNearestAnchor(pawn, activeWork)
                : null;
            Thing? releaseAnchor = DressingAnchorService
                .FindNearestReleaseAnchor(pawn);
            Dictionary<CleanupDestination, List<Thing>> groups =
                new Dictionary<CleanupDestination, List<Thing>>();
            HashSet<IntVec3> assignedCells = new HashSet<IntVec3>();
            int keptWorkItems = 0;
            foreach (Thing item in items)
            {
                bool workTypeItem = workTypeDefs.Contains(item.def.defName);
                CleanupDestination? storageDestination;
                CleanupDestination destination;
                if (workTypeItem)
                {
                    if (workAnchor == null)
                    {
                        // WorkType defs are never thrown on the ground.
                        keptWorkItems++;
                        continue;
                    }
                    storageDestination = FindStorageDestination(pawn, item,
                        workAnchor, DressingAnchorService.RadiusFor(workAnchor),
                        costs, assignedCells)
                        ?? FindStorageDestination(pawn, item, null, 0f, costs,
                            assignedCells);
                    destination = storageDestination
                        ?? new CleanupDestination(AnchorCell(workAnchor), null);
                }
                else if (releaseAnchor != null)
                {
                    storageDestination = FindStorageDestination(pawn, item,
                        releaseAnchor,
                        DressingAnchorService.RadiusFor(releaseAnchor), costs,
                        assignedCells)
                        ?? FindStorageDestination(pawn, item, null, 0f, costs,
                            assignedCells);
                    destination = storageDestination
                        ?? new CleanupDestination(AnchorCell(releaseAnchor), null);
                }
                else
                {
                    storageDestination = FindStorageDestination(pawn, item,
                        null, 0f, costs, assignedCells);
                    destination = storageDestination
                        ?? new CleanupDestination(pawn.Position, null);
                }
                if (storageDestination.HasValue)
                {
                    assignedCells.Add(storageDestination.Value.Cell);
                }
                if (EquipmentDiagnostics.Enabled)
                {
                    EquipmentDiagnostics.Log("[CleanupDestination] pawn="
                        + pawn.LabelShort + " item=" + item.def.defName
                        + " workType=" + workTypeItem
                        + " storage=" + (storageDestination.HasValue
                            ? storageDestination.Value.Cell.ToString()
                            : "ground")
                        + " container=" + (storageDestination?.Container?.LabelShort
                            ?? "none")
                        + " dest=" + destination.Cell);
                }
                if (!groups.TryGetValue(destination, out List<Thing>? group))
                {
                    group = new List<Thing>();
                    groups[destination] = group;
                }
                group.Add(item);
            }
            foreach (KeyValuePair<CleanupDestination, List<Thing>> group in groups)
            {
                Job job = EquipmentJobFactory.CleanInventory(group.Key,
                    group.Value);
                RegisterRequired(job, required);
                result.Add(job);
            }
            EquipmentDiagnostics.Log("[InventoryCleanup] pawn=" + pawn.LabelShort
                + " mode=OrderedWork items=" + items.Count
                + " destinations=" + groups.Count
                + " workTypeItems=" + items.Count(item =>
                    workTypeDefs.Contains(item.def.defName))
                + " keptWorkItems=" + keptWorkItems);
            return result;
        }

        private static IntVec3 AnchorCell(Thing anchor)
        {
            return anchor.InteractionCell.IsValid
                ? anchor.InteractionCell
                : anchor.Position;
        }

        internal static void MarkForPickUpAndHaul(Pawn pawn, EquipmentPlan plan)
        {
            if (pawn?.inventory?.innerContainer == null || plan == null
                || !PickUpAndHaulCompat.IsAvailableFor(pawn))
            {
                return;
            }
            HashSet<string> required = RequiredDefsFor(plan);
            List<Thing> items = pawn.inventory.innerContainer
                .Where(thing => thing?.def != null
                    && !required.Contains(thing.def.defName))
                .ToList();
            if (items.Count == 0)
            {
                return;
            }
            if (PickUpAndHaulCompat.TryMarkItems(pawn, items))
            {
                MarkAttempt(pawn);
                EquipmentDiagnostics.Log("[InventoryCleanup] pawn="
                    + pawn.LabelShort + " mode=PUAH-preWork items=" + items.Count);
            }
        }

        // The work job may sit in the queue long enough for the inventory to
        // change. Rebuild the captured drop list from the live inventory and
        // keep only what the plan still does not require.
        internal static void Revalidate(Job job, Pawn pawn)
        {
            if (job == null || pawn?.inventory?.innerContainer == null
                || !requiredByJob.TryGetValue(job, out RequiredDefs? required))
            {
                return;
            }
            List<LocalTargetInfo> targets = new List<LocalTargetInfo>();
            foreach (Thing thing in pawn.inventory.innerContainer)
            {
                if (thing?.def != null && !required.Defs.Contains(thing.def.defName))
                {
                    targets.Add(new LocalTargetInfo(thing));
                }
            }
            job.targetQueueA = targets;
            EquipmentDiagnostics.Log("[InventoryCleanup] revalidated pawn="
                + pawn.LabelShort + " items=" + targets.Count);
        }

        private static HashSet<string> RequiredDefsFor(EquipmentPlan plan)
        {
            HashSet<string> required = new HashSet<string>(StringComparer.Ordinal);
            if (plan == null)
            {
                return required;
            }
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
            return required;
        }

        private static void RegisterRequired(Job job, HashSet<string> required)
        {
            if (job == null || required == null)
            {
                return;
            }
            if (requiredByJob.TryGetValue(job, out _))
            {
                return;
            }
            requiredByJob.Add(job, new RequiredDefs { Defs = required });
        }

        private static CleanupDestination? FindStorageDestination(Pawn pawn,
            Thing item, Thing? centerAnchor, float radius, PathCostCache? costs,
            ISet<IntVec3> assigned)
        {
            if (pawn?.Map == null || item == null)
            {
                return null;
            }
            PathCostCache pathCosts = costs ?? new PathCostCache();
            foreach (IHaulDestination destination in pawn.Map.haulDestinationManager
                .AllHaulDestinationsListForReading
                .Where(value => value != null && value.Accepts(item))
                .OrderBy(value => pathCosts.Cost(pawn, value.Position)))
            {
                if (destination is ISlotGroupParent parent)
                {
                    SlotGroup? group = parent.GetSlotGroup();
                    if (group?.Settings == null || group.CellsList == null)
                    {
                        continue;
                    }
                    foreach (IntVec3 cell in group.CellsList)
                    {
                        if (assigned.Contains(cell)
                            || (centerAnchor != null
                                && centerAnchor.Position.DistanceTo(cell) > radius)
                            || !pawn.CanReach(cell, PathEndMode.OnCell,
                                Danger.Deadly)
                            || !CellCanAccept(pawn.Map, group, item, cell))
                        {
                            continue;
                        }
                        return new CleanupDestination(cell, null);
                    }
                }
                else if (destination is Thing thing
                    && thing is IThingHolder holder)
                {
                    ThingOwner? owner = holder.GetDirectlyHeldThings();
                    if (owner == null || !owner.CanAcceptAnyOf(item, false))
                    {
                        continue;
                    }
                    IntVec3 cell = thing is Building building
                        && building.InteractionCell.IsValid
                        ? building.InteractionCell
                        : thing.Position;
                    if (assigned.Contains(cell)
                        || (centerAnchor != null
                            && thing.Position.DistanceTo(centerAnchor.Position) > radius)
                        || !pawn.CanReach(cell, PathEndMode.OnCell, Danger.Deadly))
                    {
                        continue;
                    }
                    return new CleanupDestination(cell, thing);
                }
            }
            return null;
        }

        private static bool CellCanAccept(Map map, SlotGroup group,
            Thing item, IntVec3 cell)
        {
            if (group?.Settings == null
                || !group.Settings.AllowedToAccept(item))
            {
                return false;
            }
            foreach (Thing occupant in map.thingGrid.ThingsListAt(cell))
            {
                if (occupant == null || occupant == item)
                {
                    continue;
                }
                if (!occupant.CanStackWith(item)
                    || occupant.stackCount >= occupant.def.stackLimit)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool CanRun(Pawn pawn, bool ignoreBusy)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.Drafted
                || pawn.InMentalState || pawn.jobs?.jobQueue == null)
            {
                return false;
            }
            int now = Find.TickManager?.TicksGame ?? 0;
            if (throttles.TryGetValue(pawn, out Throttle? throttle)
                && now < throttle.NextAttemptTick)
            {
                return false;
            }
            if (pawn.jobs.curJob?.playerForced == true
                || pawn.jobs.jobQueue.AnyPlayerForced)
            {
                return false;
            }
            if (!ignoreBusy)
            {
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
            }
            return true;
        }

        private static void MarkAttempt(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            int now = Find.TickManager?.TicksGame ?? 0;
            Throttle throttle = throttles.GetOrCreateValue(pawn);
            throttle.NextAttemptTick = now + CleanupCooldownTicks;
        }

        private static bool HasRemovalJob(IReadOnlyList<Job> dressJobs,
            Apparel worn)
        {
            foreach (Job job in dressJobs)
            {
                if (job?.def == JobDefOf.RemoveApparel
                    && job.targetA.Thing == worn)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
