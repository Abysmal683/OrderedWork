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
        public int PendingCells { get; set; }
        public int BlockedCells { get; set; }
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
            bool emergencyActive = true)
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
                int pendingCells = 0;
                int blockedCells = 0;
                foreach (ApparelSlotKey cell in desired)
                {
                    bool hasWorn = worn != null && worn.TryGetValue(cell, out string? wornDef)
                        && !string.IsNullOrEmpty(wornDef)
                        && MatchesCellAlternative(set, cell, wornDef);
                    if (hasWorn)
                    {
                        wornCells++;
                    }

                    if (IsBlockedByHigher(set, cell, plan, sets))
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
                    if (worn == null)
                    {
                        if (string.Equals(selection.SetId, set.Id, StringComparison.Ordinal)
                            || MatchesCellAlternative(set, cell, selection.DefName))
                        {
                            wornCells++;
                        }
                    }
                    else if (!hasWorn
                        && (string.Equals(selection.SetId, set.Id, StringComparison.Ordinal)
                            || MatchesCellAlternative(set, cell, selection.DefName)))
                    {
                        pendingCells++;
                    }
                }

                int filled = ownerCells + sharedCells;
                bool hasOpenCell = desired.Count > blockedCells;
                EquipmentTagStatus status;
                if (desired.Count == 0 || (wornCells == 0 && pendingCells == 0
                    && !hasOpenCell))
                {
                    status = EquipmentTagStatus.Inactive;
                }
                else if (wornCells >= desired.Count)
                {
                    status = EquipmentTagStatus.Complete;
                }
                else if (wornCells > 0)
                {
                    status = EquipmentTagStatus.Contributing;
                }
                else if (set.Role == EquipmentSetRole.Emergency && !emergencyActive
                    && hasOpenCell)
                {
                    status = EquipmentTagStatus.Paused;
                }
                else if (set.Role == EquipmentSetRole.WorkType && hasOpenCell)
                {
                    status = EquipmentTagStatus.Pending;
                }
                else if (pendingCells > 0 && hasOpenCell)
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
                    PendingCells = pendingCells,
                    BlockedCells = blockedCells,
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

            int setRank = RoleRank(set.Role);
            int selectionRank = SourceRank(selection.Source);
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

        private static bool MatchesCellAlternative(EquipmentSet set, ApparelSlotKey cell,
            string defName)
        {
            CellRule? rule = set.Cells?.FirstOrDefault(value => value != null
                && value.Cell == cell);
            return rule?.Alternatives != null && rule.Alternatives.Any(value =>
                value != null
                && string.Equals(value.DefName, defName, StringComparison.Ordinal));
        }

        private static int SourceRank(EquipmentSelectionSource source)
        {
            return source switch
            {
                EquipmentSelectionSource.Forced => 0,
                EquipmentSelectionSource.Mandatory => 1,
                EquipmentSelectionSource.Emergency => 2,
                EquipmentSelectionSource.WorkType => 3,
                EquipmentSelectionSource.Principal => 4,
                _ => 99
            };
        }

        private static int RoleRank(EquipmentSetRole role)
        {
            return role switch
            {
                EquipmentSetRole.Mandatory => 1,
                EquipmentSetRole.Emergency => 2,
                EquipmentSetRole.WorkType => 3,
                EquipmentSetRole.Principal => 4,
                _ => 99
            };
        }
    }
}
