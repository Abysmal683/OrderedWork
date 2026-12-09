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
    internal static class EquipmentPrimaryPlanner
    {
        internal static void BuildPrimaryJobs(Pawn pawn, PawnWorkOrder entry,
            EquipmentPlan plan, IReadOnlyList<EquipmentSet> activeSets,
            WorkTypeDef? activeWork, Job? sourceJob, int? searchRadiusOverride,
            bool wholeMap, PathCostCache pathCosts, List<Job> jobs)
        {
            if (SimpleSidearmsCompat.ShouldYieldPrimaryToSidearms(pawn)
                || SimpleSidearmsCompat.HasExplicitWeaponIntent(pawn))
            {
                return;
            }
            List<string> primaryAlternatives = plan.PrimaryEquipmentAlternatives.Count > 0
                ? plan.PrimaryEquipmentAlternatives
                : (string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                    ? new List<string>()
                    : new List<string> { plan.PrimaryEquipmentDefName });
            string? currentPrimary = pawn.equipment?.Primary?.def.defName;
            string? forcedDef = PrimaryEquipmentPolicy.LockedDefName(entry);
            List<string> huntingAlternatives = activeWork?.defName == "Hunting"
                ? WorkTypePrimaryAlternatives(activeSets, activeWork)
                : new List<string>();
            if (huntingAlternatives.Count > 0)
            {
                primaryAlternatives = huntingAlternatives
                    .Concat(primaryAlternatives.Where(value =>
                        !huntingAlternatives.Contains(value, StringComparer.Ordinal)))
                    .ToList();
            }
            EquipmentDiagnostics.Log("[OrderedWork][PrimaryProbe] " + pawn.LabelShort
                + " current=" + (currentPrimary ?? "none")
                + " alternatives=" + string.Join(",", primaryAlternatives)
                + " huntingAlternatives=" + string.Join(",", huntingAlternatives)
                + " forced=" + (forcedDef ?? "none"));

            if (activeWork?.defName == "Hunting"
                && TryBuildHuntingWeaponJob(pawn, huntingAlternatives,
                    currentPrimary, searchRadiusOverride, wholeMap, pathCosts, jobs))
            {
                return;
            }
            if (TryBuildWorkToolJob(pawn, activeWork, sourceJob, jobs))
            {
                return;
            }

            // A manual lock is authoritative even when the equipped Def is not
            // part of the current WorkType set. Otherwise the fallback tag
            // planner replaces the locked weapon with the next tag primary.
            if (forcedDef != null
                && string.Equals(currentPrimary, forcedDef, StringComparison.Ordinal))
            {
                return;
            }
            if (forcedDef != null)
            {
                // A lock means OrderedWork must not replace the current
                // primary. Only restore it when the pawn has no primary at
                // all; if another system (for example sidearms) changed it,
                // do not fight that system with a second equip cycle.
                if (!string.IsNullOrWhiteSpace(currentPrimary))
                {
                    return;
                }
                TryBuildPrimaryJob(pawn, forcedDef, searchRadiusOverride, wholeMap,
                    pathCosts, jobs, qualityFirst: true);
                return;
            }

            foreach (string defName in primaryAlternatives)
            {
                bool lockedDef = forcedDef != null
                    && string.Equals(forcedDef, defName, StringComparison.Ordinal);
                if (string.Equals(currentPrimary, defName, StringComparison.Ordinal))
                {
                    if (lockedDef)
                    {
                        // A locked primary is fixed in hand; do not replace it
                        // with another copy.
                        return;
                    }
                    ThingWithComps? currentWeapon = pawn.equipment?.Primary;
                    if (currentWeapon != null
                        && TryBuildPrimaryUpgrade(pawn, currentWeapon,
                            searchRadiusOverride, wholeMap, pathCosts, jobs))
                    {
                        return;
                    }
                    return;
                }
                if (TryBuildPrimaryJob(pawn, defName, searchRadiusOverride, wholeMap,
                    pathCosts, jobs, qualityFirst: lockedDef))
                {
                    return;
                }
            }

            if (forcedDef == null)
            {
                return;
            }

            // Force fallback B: while the forced weapon is unavailable, let the
            // highest tag primary fill the hand without cancelling the force.
            foreach (EquipmentSet set in activeSets
                .OrderBy(value => EquipmentPriority.Rank(value.Role))
                .ThenBy(value => value.Order))
            {
                foreach (string defName in set.PrimaryEquipmentAlternatives
                    ?? new List<string>())
                {
                    if (string.Equals(defName, forcedDef, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (string.Equals(currentPrimary, defName, StringComparison.Ordinal))
                    {
                        return;
                    }
                    if (TryBuildPrimaryJob(pawn, defName, searchRadiusOverride, wholeMap,
                        pathCosts, jobs))
                    {
                        return;
                    }
                }
            }
        }

        private static List<string> WorkTypePrimaryAlternatives(
            IReadOnlyList<EquipmentSet> sets, WorkTypeDef workType)
        {
            EquipmentSet? set = sets.FirstOrDefault(value =>
                value != null
                && value.Role == EquipmentSetRole.WorkType
                && string.Equals(value.WorkTypeDefName, workType.defName,
                    StringComparison.Ordinal));
            return set?.PrimaryEquipmentAlternatives != null
                ? new List<string>(set.PrimaryEquipmentAlternatives)
                : new List<string>();
        }

        private static bool TryBuildHuntingWeaponJob(Pawn pawn,
            IReadOnlyList<string> workTypeAlternatives, string? currentPrimary,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            ThingWithComps? current = pawn.equipment?.Primary;
            bool currentRanged = current?.def?.IsRangedWeapon == true;
            bool currentMatches = currentRanged
                && (workTypeAlternatives.Count == 0
                    || workTypeAlternatives.Contains(current!.def.defName,
                        StringComparer.Ordinal));
            if (currentMatches)
            {
                return true;
            }

            foreach (string defName in workTypeAlternatives)
            {
                ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def?.IsRangedWeapon != true)
                {
                    continue;
                }
                if (TryBuildPrimaryJob(pawn, defName, searchRadiusOverride,
                    wholeMap, pathCosts, jobs))
                {
                    return true;
                }
            }

            foreach (Thing thing in pawn.inventory.innerContainer)
            {
                if (thing is not ThingWithComps weapon
                    || weapon.def?.IsRangedWeapon != true)
                {
                    continue;
                }
                if (string.Equals(currentPrimary, weapon.def.defName,
                    StringComparison.Ordinal))
                {
                    return true;
                }
                jobs.Add(EquipmentJobFactory.Equip(weapon, true, autonomous: true));
                EquipmentDiagnostics.Log("[OrderedWork][HuntWeapon] pawn="
                    + pawn.LabelShort + " def=" + weapon.def.defName
                    + " source=inventory");
                return true;
            }
            return currentRanged;
        }

        private static bool TryBuildWorkToolJob(Pawn pawn, WorkTypeDef? workType,
            Job? sourceJob, List<Job> jobs)
        {
            if (workType == null || pawn.inventory?.innerContainer == null)
            {
                return false;
            }
            bool butcherJob = IsButcherJob(sourceJob);
            HashSet<StatDef> relevant = RelevantStats(workType, butcherJob);
            ThingWithComps? current = pawn.equipment?.Primary;
            ThingWithComps? best = current;
            float bestScore = current?.def != null
                ? ToolScore(current.def, relevant)
                : 0f;
            if (EquipmentDiagnostics.Enabled)
            {
                EquipmentDiagnostics.Log("[WorkTool] pawn=" + pawn.LabelShort
                    + " workType=" + workType.defName
                    + " butcherJob=" + butcherJob
                    + " stats=" + string.Join("|", relevant.Select(value =>
                        value.defName))
                    + " current=" + (current?.def?.defName ?? "none")
                    + " currentScore=" + bestScore.ToString("0.###")
                    + " actualInventory=" + string.Join("|",
                        pawn.inventory.innerContainer
                            .OfType<ThingWithComps>()
                            .Select(value => value.def.defName)));
            }
            foreach (Thing thing in pawn.inventory.innerContainer)
            {
                if (thing is not ThingWithComps weapon || weapon.def == null)
                {
                    continue;
                }
                if (!weapon.def.IsWeapon
                    && (weapon.def.tools == null || weapon.def.tools.Count == 0))
                {
                    continue;
                }
                float score = ToolScore(weapon.def, relevant);
                if (EquipmentDiagnostics.Enabled && score > 0f)
                {
                    EquipmentDiagnostics.Log("[WorkToolInventory] pawn="
                        + pawn.LabelShort + " def=" + weapon.def.defName
                        + " score=" + score.ToString("0.###"));
                }
                if (score > bestScore)
                {
                    best = weapon;
                    bestScore = score;
                }
            }
            if (best == null || bestScore <= 0f)
            {
                return false;
            }
            if (ReferenceEquals(best, current))
            {
                if (EquipmentDiagnostics.Enabled)
                {
                    EquipmentDiagnostics.Log("[WorkToolKeep] pawn="
                        + pawn.LabelShort + " def=" + best.def.defName);
                }
                return true;
            }
            jobs.Add(EquipmentJobFactory.Equip(best, true, autonomous: true));
            if (EquipmentDiagnostics.Enabled)
            {
                EquipmentDiagnostics.Log("[WorkToolEquip] pawn=" + pawn.LabelShort
                    + " def=" + best.def.defName
                    + " score=" + bestScore.ToString("0.###"));
            }
            return true;
        }

        private static float ToolScore(ThingDef def, HashSet<StatDef> relevant)
        {
            if (def.equippedStatOffsets == null)
            {
                return 0f;
            }
            float score = 0f;
            foreach (StatModifier modifier in def.equippedStatOffsets)
            {
                if (modifier != null && modifier.value > 0f
                    && modifier.stat != null && relevant.Contains(modifier.stat))
                {
                    score += modifier.value;
                }
            }
            return score;
        }

        private static HashSet<StatDef> RelevantStats(WorkTypeDef workType,
            bool butcherJob)
        {
            // WorkPanel uses this same index; it discovers stats from each
            // StatDef's skill metadata instead of a hardcoded WorkType switch.
            HashSet<StatDef> stats = new HashSet<StatDef>(
                StatIndex.GetFor(workType));
            stats.Add(StatDefOf.WorkSpeedGlobal);
            if (stats.Count == 0)
            {
                stats.Add(StatDefOf.GeneralLaborSpeed);
            }
            if (!butcherJob && workType.defName == "Cooking")
            {
                stats.RemoveWhere(stat => stat != null
                    && (stat.defName.IndexOf("Butcher", StringComparison.OrdinalIgnoreCase) >= 0
                        || stat.defName.IndexOf("Meat", StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return stats;
        }

        private static bool IsButcherJob(Job? job)
        {
            return job?.workGiverDef?.defName != null
                && job.workGiverDef.defName.IndexOf("Butcher",
                    StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool TryBuildPrimaryUpgrade(Pawn pawn, ThingWithComps current,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs)
        {
            if (current?.def == null)
            {
                return false;
            }
            ThingWithComps? candidate = EquipmentStockService.FindInventoryEquipment(
                pawn, current.def.defName);
            ThingWithComps? ground = EquipmentStockService.FindAvailableEquipment(
                pawn, current.def.defName, searchRadiusOverride, wholeMap, pathCosts);
            EquipmentDiagnostics.Log("[OrderedWork][WeaponProbe] " + pawn.LabelShort
                + " current=" + DescribeWeapon(current)
                + " inventory=" + DescribeWeapon(candidate)
                + " ground=" + DescribeWeapon(ground));
            if (candidate == null || !EquipmentStockService.IsBetterWeapon(candidate, current))
            {
                candidate = ground;
            }
            bool better = candidate != null
                && EquipmentStockService.IsBetterWeapon(candidate, current);
            EquipmentDiagnostics.Log("[OrderedWork][WeaponProbe] better=" + better
                + " candidate=" + DescribeWeapon(candidate));
            if (!better)
            {
                return false;
            }
            Job job = EquipmentJobFactory.Equip(candidate!, !candidate!.Spawned, autonomous: true);
            jobs.Add(job);
            return true;
        }

        private static string DescribeWeapon(ThingWithComps? weapon)
        {
            if (weapon?.def == null)
            {
                return "none";
            }
            return weapon.def.defName
                + "(quality=" + (weapon.TryGetQuality(out QualityCategory quality)
                    ? quality.ToString() : "none")
                + ",stuff=" + (weapon.Stuff?.defName ?? "none")
                + ",hp=" + weapon.HitPoints + "/" + weapon.MaxHitPoints
                + ",score=" + EquipmentStockService.WeaponScore(weapon).ToString("0.###")
                + ")";
        }

        private static bool TryBuildPrimaryJob(Pawn pawn, string defName,
            int? searchRadiusOverride, bool wholeMap, PathCostCache pathCosts,
            List<Job> jobs, bool qualityFirst = false)
        {
            ThingWithComps? equipment = EquipmentStockService.FindInventoryEquipment(
                pawn, defName, qualityFirst);
            if (equipment != null)
            {
                jobs.Add(EquipmentJobFactory.Equip(equipment, true, autonomous: true));
                return true;
            }

            equipment = EquipmentStockService.FindAvailableEquipment(
                pawn, defName, searchRadiusOverride, wholeMap, pathCosts, qualityFirst);
            if (equipment != null)
            {
                jobs.Add(EquipmentJobFactory.Equip(equipment, false, autonomous: true));
                return true;
            }
            return false;
        }

    }
}
