using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    public enum EquipmentTagStatus
    {
        Inactive = 0,
        Contributing = 1,
        Pending = 2,
        Complete = 3,
        Paused = 4
    }

    public enum EquipmentTagCoverage
    {
        Inactive = 0,
        Contributing = 1,
        Pending = 2,
        Complete = 3
    }

    /// <summary>Read-only status of one active set/tag in a resolved plan.</summary>
    public sealed class EquipmentTagState
    {
        public string SetId { get; set; } = "";
        public string Name { get; set; } = "";
        public EquipmentSetRole Role { get; set; }
        public int Order { get; set; }
        public int DesiredCells { get; set; }
        public int FilledCells { get; set; }
        public int OwnerCells { get; set; }
        public int SharedCells { get; set; }
        public int WornCells { get; set; }
        public int ForcedCells { get; set; }
        public int PendingCells { get; set; }
        public int BlockedCells { get; set; }
        public bool FunctionActive { get; set; }
        public EquipmentTagCoverage Coverage { get; set; }
        public EquipmentTagCoverage PrimaryCoverage { get; set; }
        public EquipmentTagCoverage InventoryCoverage { get; set; }
        public EquipmentTagStatus Status { get; set; }
    }

    /// <summary>
    /// Measures active tags against the resolved plan. A tag is complete when
    /// every desired direct cell is covered by a selected piece that belongs to
    /// the tag or matches one of that tag's alternatives for the same cell.
    /// A different higher-layer piece does not count as shared coverage.
    /// </summary>
    public static class EquipmentTagAnalysis
    {
        public static List<EquipmentTagState> Analyze(
            IEnumerable<EquipmentSet>? activeSets,
            EquipmentPlan? plan,
            IReadOnlyDictionary<ApparelSlotKey, string>? worn = null,
            bool emergencyActive = true,
            string? equippedPrimary = null)
        {
            List<EquipmentTagState> result = new List<EquipmentTagState>();
            if (activeSets == null)
            {
                return result;
            }

            List<EquipmentSet> sets = activeSets.Where(value => value != null).ToList();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (EquipmentSet set in sets)
            {
                if (!seen.Add(set.Id))
                {
                    continue;
                }

                List<ApparelSlotKey> desired = DesiredCells(set);
                int ownerCells = 0;
                int sharedCells = 0;
                int wornCells = 0;
                int wornPlanCells = 0;
                int wornAlternativeCells = 0;
                int forcedCells = 0;
                int pendingCells = 0;
                int blockedCells = 0;
                foreach (ApparelSlotKey cell in desired)
                {
                    string? wornDef = null;
                    bool hasWorn = worn != null && worn.TryGetValue(cell, out wornDef)
                        && !string.IsNullOrEmpty(wornDef)
                        && MatchesCellAlternative(set, cell, wornDef);
                    if (hasWorn)
                    {
                        wornCells++;
                    }

                    bool blockedByHigher = IsBlockedByHigher(set, cell, plan, sets);
                    if (blockedByHigher)
                    {
                        blockedCells++;
                    }

                    if (plan == null || !plan.ByCell.TryGetValue(cell,
                            out EquipmentSelection? selection) || selection == null)
                    {
                        continue;
                    }
                    if (string.Equals(selection.SetId, set.Id, StringComparison.Ordinal))
                    {
                        ownerCells++;
                    }
                    else if (MatchesCellAlternative(set, cell, selection.DefName))
                    {
                        sharedCells++;
                    }
                    bool matchesSelection = string.Equals(selection.SetId, set.Id,
                            StringComparison.Ordinal)
                        || MatchesCellAlternative(set, cell, selection.DefName);
                    if (hasWorn && string.Equals(selection.DefName, wornDef,
                            StringComparison.Ordinal))
                    {
                        wornPlanCells++;
                    }
                    else if (hasWorn && !blockedByHigher)
                    {
                        wornAlternativeCells++;
                    }
                    if (worn == null)
                    {
                        if (matchesSelection)
                        {
                            wornCells++;
                            wornPlanCells++;
                        }
                    }
                    else if (!hasWorn && matchesSelection)
                    {
                        if (selection.Source == EquipmentSelectionSource.Forced
                            && string.IsNullOrEmpty(selection.SetId))
                        {
                            forcedCells++;
                        }
                        else
                        {
                            pendingCells++;
                        }
                    }
                }

                int filled = ownerCells + sharedCells;
                int covered = wornPlanCells + forcedCells;
                bool hasOpenCell = desired.Count > blockedCells;
                bool functionActive = set.Role != EquipmentSetRole.Emergency || emergencyActive;
                EquipmentTagCoverage coverage;
                if (desired.Count == 0 || (covered == 0 && wornAlternativeCells == 0
                    && pendingCells == 0 && !hasOpenCell))
                {
                    coverage = EquipmentTagCoverage.Inactive;
                }
                else if (covered >= desired.Count)
                {
                    coverage = EquipmentTagCoverage.Complete;
                }
                else if (pendingCells > 0 || wornAlternativeCells > 0)
                {
                    coverage = EquipmentTagCoverage.Pending;
                }
                else if (covered > 0)
                {
                    coverage = EquipmentTagCoverage.Contributing;
                }
                else if (!hasOpenCell)
                {
                    coverage = EquipmentTagCoverage.Inactive;
                }
                else if (worn != null
                    && (pendingCells > 0
                        || (set.Role == EquipmentSetRole.WorkType && functionActive)
                        || (set.Role == EquipmentSetRole.Emergency && !functionActive)))
                {
                    coverage = EquipmentTagCoverage.Pending;
                }
                else
                {
                    coverage = EquipmentTagCoverage.Inactive;
                }

                EquipmentTagStatus status;
                if (coverage == EquipmentTagCoverage.Complete)
                {
                    status = EquipmentTagStatus.Complete;
                }
                else if (coverage == EquipmentTagCoverage.Contributing)
                {
                    status = EquipmentTagStatus.Contributing;
                }
                else if (coverage == EquipmentTagCoverage.Pending && !functionActive)
                {
                    status = EquipmentTagStatus.Paused;
                }
                else if (coverage == EquipmentTagCoverage.Pending)
                {
                    status = EquipmentTagStatus.Pending;
                }
                else
                {
                    status = EquipmentTagStatus.Inactive;
                }

                result.Add(new EquipmentTagState
                {
                    SetId = set.Id,
                    Name = set.Name,
                    Role = set.Role,
                    Order = set.Order,
                    DesiredCells = desired.Count,
                    FilledCells = filled,
                    OwnerCells = ownerCells,
                    SharedCells = sharedCells,
                    WornCells = wornCells,
                    ForcedCells = forcedCells,
                    PendingCells = pendingCells,
                    BlockedCells = blockedCells,
                    FunctionActive = functionActive,
                    Coverage = coverage,
                    PrimaryCoverage = PrimaryCoverageFor(set, plan, functionActive,
                        equippedPrimary),
                    InventoryCoverage = InventoryCoverageFor(set, plan),
                    Status = status
                });
            }

            return result;
        }

        public static bool HasFreeDesiredCell(EquipmentSet set, EquipmentPlan? plan,
            IEnumerable<EquipmentSet>? activeSets)
        {
            List<EquipmentSet> sets = activeSets?.Where(value => value != null).ToList()
                ?? new List<EquipmentSet>();
            return DesiredCells(set).Any(cell => !IsBlockedByHigher(set, cell, plan, sets));
        }

        private static List<ApparelSlotKey> DesiredCells(EquipmentSet set)
        {
            return (set.Cells ?? new List<CellRule>())
                .Where(rule => rule != null && rule.Alternatives != null
                    && rule.Alternatives.Any(value => value != null
                        && !string.IsNullOrWhiteSpace(value.DefName)))
                .Select(rule => rule.Cell)
                .Distinct()
                .ToList();
        }

        private static bool IsBlockedByHigher(EquipmentSet set, ApparelSlotKey cell,
            EquipmentPlan? plan, IReadOnlyList<EquipmentSet> activeSets)
        {
            if (plan == null || !plan.ByCell.TryGetValue(cell,
                    out EquipmentSelection? selection) || selection == null
                || string.Equals(selection.SetId, set.Id, StringComparison.Ordinal)
                || MatchesCellAlternative(set, cell, selection.DefName))
            {
                return false;
            }

            int setRank = EquipmentPriority.Rank(set.Role);
            int selectionRank = EquipmentPriority.Rank(selection.Source);
            if (selectionRank < setRank)
            {
                return true;
            }
            if (selectionRank > setRank)
            {
                return false;
            }

            EquipmentSet? selectionSet = activeSets.FirstOrDefault(value =>
                string.Equals(value.Id, selection.SetId, StringComparison.Ordinal));
            return selectionSet != null && selectionSet.Order < set.Order;
        }

        private static bool HasAnyContent(EquipmentSet set)
        {
            return (set.Cells != null && set.Cells.Any(rule => rule != null
                    && rule.Alternatives != null
                    && rule.Alternatives.Any(value => value != null
                        && !string.IsNullOrWhiteSpace(value.DefName))))
                || (set.PrimaryEquipmentAlternatives != null
                    && set.PrimaryEquipmentAlternatives.Count > 0)
                || (set.Inventory != null && set.Inventory.Any(value => value != null
                    && value.Expected > 0));
        }

        private static EquipmentTagCoverage PrimaryCoverageFor(EquipmentSet set,
            EquipmentPlan? plan, bool functionActive, string? equippedPrimary)
        {
            if (set.PrimaryEquipmentAlternatives == null
                || set.PrimaryEquipmentAlternatives.Count == 0)
            {
                return HasAnyContent(set)
                    ? EquipmentTagCoverage.Complete
                    : EquipmentTagCoverage.Inactive;
            }

            bool ownsPlan = plan != null
                && string.Equals(plan.PrimaryOwnerSetId, set.Id, StringComparison.Ordinal);
            bool matchesEquipped = !string.IsNullOrWhiteSpace(equippedPrimary)
                && set.PrimaryEquipmentAlternatives.Contains(equippedPrimary);
            bool isPlanned = plan != null
                && string.Equals(plan.PrimaryEquipmentDefName, equippedPrimary,
                    StringComparison.Ordinal);

            if (matchesEquipped)
            {
                if (ownsPlan)
                {
                    return isPlanned
                        ? EquipmentTagCoverage.Complete
                        : EquipmentTagCoverage.Pending;
                }
                return EquipmentTagCoverage.Contributing;
            }

            if (plan == null)
            {
                return functionActive
                    ? EquipmentTagCoverage.Inactive
                    : EquipmentTagCoverage.Pending;
            }

            bool expected = ownsPlan
                || plan.PrimaryContributorSetIds.Contains(set.Id)
                || (!string.IsNullOrWhiteSpace(plan.PrimaryEquipmentDefName)
                    && set.PrimaryEquipmentAlternatives.Contains(
                        plan.PrimaryEquipmentDefName));
            if (expected)
            {
                return EquipmentTagCoverage.Pending;
            }
            return functionActive
                ? EquipmentTagCoverage.Inactive
                : EquipmentTagCoverage.Pending;
        }

        private static EquipmentTagCoverage InventoryCoverageFor(EquipmentSet set,
            EquipmentPlan? plan)
        {
            if (plan == null)
            {
                return EquipmentTagCoverage.Inactive;
            }
            List<InventoryPlanEntry> entries = plan.InventoryEntries
                .Where(value => value.SourceSetIds.Contains(set.Id))
                .ToList();
            if (entries.Count == 0 || entries.Sum(value => value.Target) <= 0)
            {
                return HasAnyContent(set)
                    ? EquipmentTagCoverage.Complete
                    : EquipmentTagCoverage.Inactive;
            }
            if (entries.All(value => value.Missing <= 0))
            {
                return EquipmentTagCoverage.Complete;
            }
            return entries.Any(value => value.Available > 0)
                ? EquipmentTagCoverage.Contributing
                : EquipmentTagCoverage.Pending;
        }

        private static bool MatchesCellAlternative(EquipmentSet set, ApparelSlotKey cell,
            string defName)
        {
            CellRule? rule = set.Cells?.FirstOrDefault(value => value != null
                && value.Cell == cell);
            return rule?.Alternatives != null && rule.Alternatives.Any(value =>
                value != null
                && string.Equals(value.DefName, defName, StringComparison.Ordinal));
        }


    }
}
