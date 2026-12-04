using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Jobs;
using RimWorld;
using Verse;
using Verse.AI;

namespace OrderedWork.Services
{
    /// <summary>Orders concrete jobs without mutating them.</summary>
    internal static class EquipmentJobOrderer
    {
        internal static List<Job> OrderGroundByDistance(Pawn pawn, List<Job> jobs,
            PathCostCache pathCosts)
        {
            List<Job> remaining = jobs.Where(IsTravelJob).ToList();
            // Greedy nearest-neighbour route: after each ground item is worn,
            // the next target is measured from that item, not from the original
            // pawn position. Path cost includes walls and reachability.
            List<Job> route = new List<Job>(remaining.Count);
            IntVec3 current = pawn.Position;
            while (remaining.Count > 0)
            {
                Job best = remaining[0];
                float bestCost = pathCosts.Cost(pawn, best.targetA.Thing, current);
                for (int i = 1; i < remaining.Count; i++)
                {
                    float cost = pathCosts.Cost(pawn, remaining[i].targetA.Thing, current);
                    if (cost < bestCost)
                    {
                        best = remaining[i];
                        bestCost = cost;
                    }
                }
                route.Add(best);
                remaining.Remove(best);
                current = best.targetA.Thing.Position;
            }

            // Inventory wear is stationary and cheap. Do it first, then walk
            // the ground route, then leave the remaining jobs in their order.
            List<Job> result = new List<Job>(jobs.Count);
            result.AddRange(jobs.Where(job => job != null
                && EquipmentJobDefs.IsInventoryWear(job)));
            // Vanilla free-cell wear is a real parallel optimizer, but it is
            // cheaper to place it before the walking route.
            result.AddRange(jobs.Where(job => job != null
                && job.def == JobDefOf.Wear && !IsTravelJob(job)));
            result.AddRange(route);
            result.AddRange(jobs.Where(job => job != null
                && !EquipmentJobDefs.IsInventoryWear(job)
                && job.def != JobDefOf.Wear
                && !IsTravelJob(job)));
            return result;
        }

        private static bool IsTravelJob(Job? job)
        {
            if (EquipmentJobDefs.IsOutfitStandWear(job))
            {
                return job?.targetB.Thing?.Spawned == true;
            }
            if (job?.targetA.Thing?.Spawned != true)
            {
                return false;
            }
            return EquipmentJobDefs.IsGroundWear(job)
                || job.def == JobDefOf.Wear
                || job.def == JobDefOf.Equip
                || job.def == JobDefOf.TakeInventory
                || job.def == JobDefOf.TakeCountToInventory;
        }
        internal static List<Job> OrderJobs(EquipmentPlan plan, List<Job> jobs)
        {
            if (plan.ExecutionOrder.Count == 0 || jobs.Count < 2)
            {
                return jobs;
            }

            List<Job> ordered = new List<Job>(jobs.Count);
            HashSet<Job> used = new HashSet<Job>();
            foreach (EquipmentEntry entry in plan.ExecutionOrder)
            {
                Job? match = null;
                if (entry.Kind == EquipmentEntryKind.ApparelCell
                    && plan.ByCell.TryGetValue(entry.Cell, out EquipmentSelection? selection))
                {
                    match = jobs.FirstOrDefault(job => EquipmentJobDefs.IsWearJob(job)
                        && job.targetA.Thing?.def.defName == selection.DefName);
                }
                else if (entry.Kind == EquipmentEntryKind.Weapon)
                {
                    match = jobs.FirstOrDefault(job => EquipmentJobDefs.IsEquipJob(job));
                }
                else if (entry.Kind == EquipmentEntryKind.InventoryItem)
                {
                    match = jobs.FirstOrDefault(job => job.def == JobDefOf.TakeInventory
                        && job.targetA.Thing?.def.defName == entry.DefName);
                }

                if (match != null && used.Add(match))
                {
                    ordered.Add(match);
                }
            }
            foreach (Job job in jobs)
            {
                if (used.Add(job))
                {
                    ordered.Add(job);
                }
            }
            return ordered;
        }
    }
}
