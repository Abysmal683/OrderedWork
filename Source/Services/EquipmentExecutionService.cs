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
    internal static class EquipmentExecutionService
    {
        public static int EquipNow(
            Pawn pawn,
            PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets,
            int? searchRadiusOverride = null,
            bool wholeMap = false)
        {
            if (!CanExecute(pawn, entry))
            {
                return -1;
            }

            try
            {
                EquipmentPlan plan;
                List<Job> jobs = BuildDressJobs(
                    pawn,
                    entry,
                    catalog,
                    sets,
                    null,
                    searchRadiusOverride,
                    wholeMap,
                    out plan);
                if (jobs.Count == 0)
                {
                    if (plan.Selections.Count == 0 && string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                        && plan.Inventory.Count == 0)
                    {
                        OrderedWorkMod.DebugLog("No active equipment plan for " + pawn.LabelShort
                            + "; vanilla behavior remains in control.", OrderedWorkLogCategory.Equipment);
                        return -1;
                    }
                    return 0;
                }

                bool first = true;
                foreach (Job job in jobs)
                {
                    Queue(pawn, job, ref first);
                }
                EquipmentDressTracker.Register(pawn, jobs);

                if (plan.MandatoryUncovered.Count > 0)
                {
                    OrderedWorkMod.DebugLog("Equip now for " + pawn.LabelShort + ": mandatory coverage uncovered: "
                        + string.Join(", ", plan.MandatoryUncovered.Select(cell => cell.ToString()))
                        + ".", OrderedWorkLogCategory.Equipment);
                }

                OrderedWorkMod.DebugLog("Equip now for " + pawn.LabelShort + ": queued " + jobs.Count
                    + " job(s), conflicts " + plan.Conflicts.Count + ".", OrderedWorkLogCategory.Equipment);
                return jobs.Count;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce("[Ordered Work] Equip now failed: " + exception, 817237);
                return -1;
            }
        }

        public static List<Job> BuildDressJobs(
            Pawn pawn,
            PawnWorkOrder? entry,
            EquipmentCatalogSnapshot catalog,
            List<EquipmentSet> sets,
            WorkTypeDef? activeWorkOverride,
            int? searchRadiusOverride,
            bool wholeMap,
            out EquipmentPlan plan)
        {
            List<Job> jobs = new List<Job>();
            plan = new EquipmentPlan();
            if (!CanExecute(pawn, entry))
            {
                return jobs;
            }

            Func<string, bool> available = defName =>
                EquipmentStockService.FindAvailableApparel(pawn, defName, searchRadiusOverride, wholeMap) != null;
            plan = EquipmentPlanBuilder.BuildPlan(
                pawn,
                entry!,
                catalog,
                sets,
                available,
                activeWorkOverride);
            if (plan.Selections.Count == 0 && string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                && plan.Inventory.Count == 0)
            {
                return jobs;
            }

            foreach (EquipmentSelection selection in plan.Selections)
            {
                if (pawn.apparel.WornApparel.Any(value => value.def.defName == selection.DefName))
                {
                    continue;
                }

                Apparel? apparel = EquipmentStockService.FindAvailableApparel(
                    pawn,
                    selection.DefName,
                    searchRadiusOverride,
                    wholeMap);
                if (apparel != null)
                {
                    jobs.Add(JobMaker.MakeJob(JobDefOf.Wear, apparel));
                }
            }

            List<string> primaryAlternatives = plan.PrimaryEquipmentAlternatives.Count > 0
                ? plan.PrimaryEquipmentAlternatives
                : (string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                    ? new List<string>()
                    : new List<string> { plan.PrimaryEquipmentDefName });
            string? currentPrimary = pawn.equipment?.Primary?.def.defName;
            if (!string.IsNullOrWhiteSpace(currentPrimary) && primaryAlternatives.Contains(currentPrimary))
            {
                primaryAlternatives.Clear();
            }

            foreach (string defName in primaryAlternatives)
            {
                ThingWithComps? equipment = EquipmentStockService.FindAvailableEquipment(
                    pawn,
                    defName,
                    searchRadiusOverride,
                    wholeMap);
                if (equipment != null)
                {
                    jobs.Add(JobMaker.MakeJob(JobDefOf.Equip, equipment));
                    break;
                }
            }

            AddInventoryJobs(pawn, plan, searchRadiusOverride, wholeMap, jobs);
            return jobs;
        }

        private static bool CanExecute(Pawn? pawn, PawnWorkOrder? entry)
        {
            return pawn != null && entry != null && pawn.Map != null && pawn.jobs != null
                && OrderedWorkMod.Settings != null && OrderedWorkMod.Settings.equipmentEnabled;
        }

        private static void AddInventoryJobs(
            Pawn pawn,
            EquipmentPlan plan,
            int? searchRadiusOverride,
            bool wholeMap,
            List<Job> jobs)
        {
            if (pawn.inventory?.innerContainer == null || plan.Inventory.Count == 0)
            {
                return;
            }

            foreach (KeyValuePair<string, int> entry in plan.Inventory.OrderBy(value => value.Key, StringComparer.Ordinal))
            {
                if (entry.Value <= 0)
                {
                    continue;
                }

                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(entry.Key);
                if (def == null)
                {
                    continue;
                }

                int current = pawn.inventory.innerContainer.TotalStackCountOfDef(def);
                int remaining = entry.Value - current;
                if (remaining <= 0)
                {
                    continue;
                }

                Thing? thing = EquipmentStockService.FindAvailableInventoryThing(
                    pawn,
                    def,
                    remaining,
                    searchRadiusOverride,
                    wholeMap);
                if (thing == null)
                {
                    continue;
                }

                int count = Math.Min(remaining, thing.stackCount);
                if (count <= 0 || !pawn.inventory.innerContainer.CanAcceptAnyOf(thing, true))
                {
                    continue;
                }

                Job job = JobMaker.MakeJob(JobDefOf.TakeInventory, thing);
                job.count = count;
                jobs.Add(job);
            }
        }

        private static void Queue(Pawn pawn, Job job, ref bool first)
        {
            if (first)
            {
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                first = false;
            }
            else
            {
                pawn.jobs.jobQueue.EnqueueLast(job, JobTag.Misc);
            }
        }
    }
}
