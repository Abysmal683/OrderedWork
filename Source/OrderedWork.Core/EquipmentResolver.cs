using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    public enum EquipmentSelectionSource
    {
        Forced = 0,
        Mandatory = 1,
        Emergency = 2,
        WorkType = 3,
        Principal = 4
    }

    public enum EquipmentConflictReason
    {
        MissingFootprint,
        PolicyDenied,
        CellOccupied,
        MandatoryUncovered,
        Unavailable
    }

    public sealed class EquipmentSelection
    {
        public string DefName { get; set; } = "";
        public EquipmentSelectionSource Source { get; set; }
        public string? SetId { get; set; }
        public int Priority { get; set; }
        public List<ApparelSlotKey> Cells { get; set; } = new List<ApparelSlotKey>();
    }

    public sealed class EquipmentConflict
    {
        public EquipmentConflictReason Reason { get; set; }
        public EquipmentSelectionSource Source { get; set; }
        public string? SetId { get; set; }
        public ApparelSlotKey? Cell { get; set; }
        public string? DefName { get; set; }
    }

    public sealed class EquipmentPlan
    {
        public List<EquipmentSelection> Selections { get; } = new List<EquipmentSelection>();
        public Dictionary<ApparelSlotKey, EquipmentSelection> ByCell { get; } =
            new Dictionary<ApparelSlotKey, EquipmentSelection>();
        public List<EquipmentConflict> Conflicts { get; } = new List<EquipmentConflict>();
        public List<ApparelSlotKey> MandatoryUncovered { get; } = new List<ApparelSlotKey>();
        public Dictionary<string, int> Inventory { get; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        public string? PrimaryEquipmentDefName { get; set; }
        public List<string> PrimaryEquipmentAlternatives { get; set; } = new List<string>();
        public List<EquipmentEntry> ExecutionOrder { get; set; } = new List<EquipmentEntry>();
        public Dictionary<ApparelSlotKey, EquipmentCellState> CellStates { get; } =
            new Dictionary<ApparelSlotKey, EquipmentCellState>();
    }

    public sealed class EquipmentResolutionContext
    {
        public IReadOnlyDictionary<string, ApparelFootprint> Footprints { get; }
        public HashSet<string> AllowedApparel { get; }
        public IReadOnlyCollection<EquipmentSet> Sets { get; }
        public string? ActiveWorkTypeDefName { get; }
        public bool EmergencyActive { get; }
        public EquipmentOverrides Overrides { get; }
        public Func<string, bool>? IsApparelAvailable { get; }
        public Func<string, string, bool>? CanWearTogether { get; }

        public EquipmentResolutionContext(
            IReadOnlyDictionary<string, ApparelFootprint>? footprints = null,
            IEnumerable<string>? allowedApparel = null,
            IEnumerable<EquipmentSet>? sets = null,
            string? activeWorkTypeDefName = null,
            bool emergencyActive = false,
            EquipmentOverrides? overrides = null,
            Func<string, bool>? isApparelAvailable = null,
            Func<string, string, bool>? canWearTogether = null)
        {
            Footprints = footprints ?? new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal);
            AllowedApparel = new HashSet<string>(
                (allowedApparel ?? Enumerable.Empty<string>())
                    .Where(value => !string.IsNullOrWhiteSpace(value)),
                StringComparer.Ordinal);
            Sets = (sets ?? Enumerable.Empty<EquipmentSet>())
                .Where(set => set != null)
                .ToList();
            ActiveWorkTypeDefName = activeWorkTypeDefName;
            EmergencyActive = emergencyActive;
            Overrides = overrides ?? new EquipmentOverrides();
            IsApparelAvailable = isApparelAvailable;
            CanWearTogether = canWearTogether;
        }
    }

    /// <summary>
    /// Pure set resolver. It selects apparel targets and inventory targets; it never equips,
    /// pathfinds, reserves or mutates a pawn.
    /// </summary>
    public static class EquipmentResolver
    {
        public static EquipmentPlan Resolve(EquipmentResolutionContext? context)
        {
            EquipmentPlan plan = new EquipmentPlan();
            if (context == null)
            {
                return plan;
            }

            HashSet<ApparelSlotKey> occupied = new HashSet<ApparelSlotKey>();
            Dictionary<ApparelSlotKey, EquipmentSelection> reservations =
                new Dictionary<ApparelSlotKey, EquipmentSelection>();
            Dictionary<ApparelSlotKey, string> impossible = new Dictionary<ApparelSlotKey, string>();
            ApplyForcedOverrides(context, plan, occupied, reservations);

            ApplySets(context, plan, occupied, reservations, impossible, EquipmentSetRole.Mandatory);
            CheckMandatoryCoverage(context, plan);
            ApplySets(context, plan, occupied, reservations, impossible, EquipmentSetRole.Emergency);
            ApplySets(context, plan, occupied, reservations, impossible, EquipmentSetRole.WorkType);
            ApplySets(context, plan, occupied, reservations, impossible, EquipmentSetRole.Principal);
            AddInventory(context, plan);
            ResolvePrimaryEquipment(context, plan);
            ApplyInventoryOverrides(context, plan);
            return plan;
        }

        private static void ApplySets(
            EquipmentResolutionContext context,
            EquipmentPlan plan,
            HashSet<ApparelSlotKey> occupied,
            Dictionary<ApparelSlotKey, EquipmentSelection> reservations,
            Dictionary<ApparelSlotKey, string> impossible,
            EquipmentSetRole role)
        {
            foreach (EquipmentSet set in OrderedSets(context).Where(set => set.Role == role))
            {
                EquipmentSelectionSource source = ToSource(set.Role);
                foreach (CellRule rule in OrderedRules(set))
                {
                    if (rule.Alternatives.Count == 0)
                    {
                        continue;
                    }

                    if (occupied.Contains(rule.Cell))
                    {
                        EquipmentSelection occupant = plan.ByCell[rule.Cell];
                        bool satisfied = rule.Alternatives.Any(value =>
                            string.Equals(value.DefName, occupant.DefName, StringComparison.Ordinal));
                        if (!satisfied)
                        {
                            MarkRuleConflict(context, plan, impossible, rule, occupant.DefName);
                        }
                        continue;
                    }

                    if (impossible.TryGetValue(rule.Cell, out string? impossibleBlocker))
                    {
                        MarkRuleConflict(context, plan, impossible, rule, impossibleBlocker ?? "");
                        continue;
                    }

                    bool selected = false;
                    bool placementFailure = false;
                    string blocker = "";
                    foreach (CellAlternative alternative in rule.Alternatives.OrderBy(value => value.Priority))
                    {
                        if (!context.AllowedApparel.Contains(alternative.DefName))
                        {
                            plan.Conflicts.Add(new EquipmentConflict
                            {
                                Reason = EquipmentConflictReason.PolicyDenied,
                                Source = source,
                                SetId = set.Id,
                                Cell = rule.Cell,
                                DefName = alternative.DefName
                            });
                            continue;
                        }

                        if (!context.Footprints.TryGetValue(alternative.DefName, out ApparelFootprint? footprint))
                        {
                            plan.Conflicts.Add(new EquipmentConflict
                            {
                                Reason = EquipmentConflictReason.MissingFootprint,
                                Source = source,
                                SetId = set.Id,
                                Cell = rule.Cell,
                                DefName = alternative.DefName
                            });
                            continue;
                        }

                        if (context.IsApparelAvailable != null && !context.IsApparelAvailable(alternative.DefName))
                        {
                            plan.Conflicts.Add(new EquipmentConflict
                            {
                                Reason = EquipmentConflictReason.Unavailable,
                                Source = source,
                                SetId = set.Id,
                                Cell = rule.Cell,
                                DefName = alternative.DefName
                            });
                            continue;
                        }

                        footprint.Normalize();

                        EquipmentSelection? incompatible = FindIncompatible(context, plan, alternative.DefName);
                        if (incompatible != null)
                        {
                            placementFailure = true;
                            if (string.IsNullOrEmpty(blocker))
                            {
                                blocker = incompatible.DefName;
                            }
                            continue;
                        }

                        ApparelSlotKey? occupiedCell = FindOccupiedCell(occupied, footprint);
                        if (occupiedCell.HasValue)
                        {
                            placementFailure = true;
                            if (string.IsNullOrEmpty(blocker))
                            {
                                plan.ByCell.TryGetValue(occupiedCell.Value, out EquipmentSelection? owner);
                                blocker = owner?.DefName ?? "";
                            }
                            continue;
                        }

                        ApparelSlotKey? reservedCell = FindReservedCell(reservations, footprint, alternative.DefName);
                        if (reservedCell.HasValue)
                        {
                            placementFailure = true;
                            if (string.IsNullOrEmpty(blocker))
                            {
                                reservations.TryGetValue(reservedCell.Value, out EquipmentSelection? reserver);
                                blocker = reserver?.DefName ?? "";
                            }
                            continue;
                        }

                        ApparelSlotKey? takenReservation = FindOccupiedBlockedCell(plan, footprint, alternative.DefName);
                        if (takenReservation.HasValue)
                        {
                            placementFailure = true;
                            if (string.IsNullOrEmpty(blocker))
                            {
                                plan.ByCell.TryGetValue(takenReservation.Value, out EquipmentSelection? owner);
                                blocker = owner?.DefName ?? "";
                            }
                            continue;
                        }

                        ApparelSlotKey? impossibleCell = FindImpossibleCell(impossible, footprint);
                        if (impossibleCell.HasValue)
                        {
                            placementFailure = true;
                            if (string.IsNullOrEmpty(blocker))
                            {
                                impossible.TryGetValue(impossibleCell.Value, out string? owner);
                                blocker = owner ?? "";
                            }
                            continue;
                        }

                        EquipmentSelection selection = new EquipmentSelection
                        {
                            DefName = alternative.DefName,
                            Source = source,
                            SetId = set.Id,
                            Priority = alternative.Priority,
                            Cells = footprint.Cells.ToList()
                        };
                        plan.Selections.Add(selection);
                        EquipmentCellStateKind selectedKind = alternative.Priority > 0
                            ? EquipmentCellStateKind.Alternative
                            : EquipmentCellStateKind.Direct;
                        foreach (ApparelSlotKey cell in selection.Cells)
                        {
                            occupied.Add(cell);
                            plan.ByCell[cell] = selection;
                            plan.CellStates[cell] = new EquipmentCellState
                            {
                                Kind = selectedKind,
                                DefName = alternative.DefName
                            };
                        }
                        foreach (ApparelSlotKey cell in footprint.BlockedCells)
                        {
                            if (!reservations.ContainsKey(cell))
                            {
                                reservations[cell] = selection;
                            }
                            if (!plan.CellStates.ContainsKey(cell))
                            {
                                plan.CellStates[cell] = new EquipmentCellState
                                {
                                    Kind = EquipmentCellStateKind.Interference,
                                    DefName = alternative.DefName
                                };
                            }
                        }
                        selected = true;
                        break;
                    }

                    if (!selected && placementFailure)
                    {
                        MarkRuleConflict(context, plan, impossible, rule, blocker);
                    }
                }
            }
        }

        private static void MarkRuleConflict(
            EquipmentResolutionContext context,
            EquipmentPlan plan,
            Dictionary<ApparelSlotKey, string> impossible,
            CellRule rule,
            string blocker)
        {
            CellAlternative? first = rule.Alternatives.OrderBy(value => value.Priority).FirstOrDefault();
            if (first == null || !context.Footprints.TryGetValue(first.DefName, out ApparelFootprint? footprint))
            {
                return;
            }

            footprint.Normalize();
            MarkCellConflict(plan, footprint, first.DefName, blocker ?? "");
            foreach (ApparelSlotKey cell in footprint.Cells)
            {
                if (plan.CellStates.TryGetValue(cell, out EquipmentCellState? state) &&
                    state != null &&
                    state.Kind == EquipmentCellStateKind.Conflict)
                {
                    impossible[cell] = blocker ?? "";
                }
            }
        }

        private static ApparelSlotKey? FindImpossibleCell(
            Dictionary<ApparelSlotKey, string> impossible,
            ApparelFootprint footprint)
        {
            foreach (ApparelSlotKey cell in footprint.Cells)
            {
                if (impossible.ContainsKey(cell))
                {
                    return cell;
                }
            }

            return null;
        }

        private static EquipmentSelection? FindIncompatible(
            EquipmentResolutionContext context,
            EquipmentPlan plan,
            string defName)
        {
            if (context.CanWearTogether == null)
            {
                return null;
            }

            foreach (EquipmentSelection existing in plan.Selections)
            {
                if (string.IsNullOrWhiteSpace(existing.DefName) ||
                    string.Equals(existing.DefName, defName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!context.CanWearTogether(defName, existing.DefName))
                {
                    return existing;
                }
            }

            return null;
        }

        private static ApparelSlotKey? FindOccupiedCell(
            HashSet<ApparelSlotKey> occupied,
            ApparelFootprint footprint)
        {
            foreach (ApparelSlotKey cell in footprint.Cells)
            {
                if (occupied.Contains(cell))
                {
                    return cell;
                }
            }

            return null;
        }

        private static ApparelSlotKey? FindReservedCell(
            Dictionary<ApparelSlotKey, EquipmentSelection> reservations,
            ApparelFootprint footprint,
            string defName)
        {
            foreach (ApparelSlotKey cell in footprint.Cells)
            {
                if (reservations.TryGetValue(cell, out EquipmentSelection? owner) &&
                    owner != null &&
                    !string.Equals(owner.DefName, defName, StringComparison.Ordinal))
                {
                    return cell;
                }
            }

            return null;
        }

        private static ApparelSlotKey? FindOccupiedBlockedCell(
            EquipmentPlan plan,
            ApparelFootprint footprint,
            string defName)
        {
            foreach (ApparelSlotKey cell in footprint.BlockedCells)
            {
                if (plan.ByCell.TryGetValue(cell, out EquipmentSelection? owner) &&
                    owner != null &&
                    !string.Equals(owner.DefName, defName, StringComparison.Ordinal))
                {
                    return cell;
                }
            }

            return null;
        }

        private static void MarkCellConflict(
            EquipmentPlan plan,
            ApparelFootprint footprint,
            string defName,
            string blocker)
        {
            foreach (ApparelSlotKey cell in footprint.Cells)
            {
                if (plan.CellStates.TryGetValue(cell, out EquipmentCellState? existing) &&
                    existing != null &&
                    (existing.Kind == EquipmentCellStateKind.Direct ||
                     existing.Kind == EquipmentCellStateKind.Alternative))
                {
                    continue;
                }

                plan.CellStates[cell] = new EquipmentCellState
                {
                    Kind = EquipmentCellStateKind.Conflict,
                    DefName = defName,
                    Blocker = blocker
                };
            }
        }

        private static IEnumerable<CellRule> OrderedRules(EquipmentSet set)
        {
            HashSet<ApparelSlotKey> seen = new HashSet<ApparelSlotKey>();
            if (set.ExecutionOrder != null)
            {
                foreach (EquipmentEntry entry in set.ExecutionOrder)
                {
                    if (entry == null || entry.Kind != EquipmentEntryKind.ApparelCell)
                    {
                        continue;
                    }

                    CellRule? rule = set.Cells.FirstOrDefault(value => value.Cell == entry.Cell);
                    if (rule != null && seen.Add(rule.Cell))
                    {
                        yield return rule;
                    }
                }
            }

            foreach (CellRule rule in set.Cells)
            {
                if (seen.Add(rule.Cell))
                {
                    yield return rule;
                }
            }
        }

        private static void ApplyForcedOverrides(
            EquipmentResolutionContext context,
            EquipmentPlan plan,
            HashSet<ApparelSlotKey> occupied,
            Dictionary<ApparelSlotKey, EquipmentSelection> reservations)
        {
            foreach (KeyValuePair<ApparelSlotKey, string> forced in context.Overrides.ForcedApparel)
            {
                if (!forced.Key.IsValid || string.IsNullOrWhiteSpace(forced.Value))
                {
                    continue;
                }

                if (!context.Footprints.TryGetValue(forced.Value, out ApparelFootprint? footprint))
                {
                    plan.Conflicts.Add(new EquipmentConflict
                    {
                        Reason = EquipmentConflictReason.MissingFootprint,
                        Source = EquipmentSelectionSource.Forced,
                        Cell = forced.Key,
                        DefName = forced.Value
                    });
                    continue;
                }

                footprint.Normalize();
                EquipmentSelection selection = new EquipmentSelection
                {
                    DefName = forced.Value,
                    Source = EquipmentSelectionSource.Forced,
                    Cells = footprint.Cells.ToList()
                };
                plan.Selections.Add(selection);
                foreach (ApparelSlotKey cell in selection.Cells)
                {
                    occupied.Add(cell);
                    plan.ByCell[cell] = selection;
                    plan.CellStates[cell] = new EquipmentCellState
                    {
                        Kind = EquipmentCellStateKind.Direct,
                        DefName = forced.Value
                    };
                }
                foreach (ApparelSlotKey cell in footprint.BlockedCells)
                {
                    if (!reservations.ContainsKey(cell))
                    {
                        reservations[cell] = selection;
                    }
                    if (!plan.CellStates.ContainsKey(cell))
                    {
                        plan.CellStates[cell] = new EquipmentCellState
                        {
                            Kind = EquipmentCellStateKind.Interference,
                            DefName = forced.Value
                        };
                    }
                }
            }
        }

        private static IEnumerable<EquipmentSet> OrderedSets(EquipmentResolutionContext context)
        {
            return context.Sets
                .Where(set => IsActive(set, context))
                .OrderBy(set => set.Role)
                .ThenBy(set => set.Order)
                .ThenBy(set => set.Id, StringComparer.Ordinal);
        }

        private static bool IsActive(EquipmentSet set, EquipmentResolutionContext context)
        {
            switch (set.Role)
            {
                case EquipmentSetRole.Emergency:
                    return context.EmergencyActive;
                case EquipmentSetRole.WorkType:
                    return !string.IsNullOrWhiteSpace(context.ActiveWorkTypeDefName) &&
                        string.Equals(set.WorkTypeDefName, context.ActiveWorkTypeDefName, StringComparison.Ordinal);
                default:
                    return true;
            }
        }

        private static EquipmentSelectionSource ToSource(EquipmentSetRole role)
        {
            switch (role)
            {
                case EquipmentSetRole.Mandatory:
                    return EquipmentSelectionSource.Mandatory;
                case EquipmentSetRole.Emergency:
                    return EquipmentSelectionSource.Emergency;
                case EquipmentSetRole.WorkType:
                    return EquipmentSelectionSource.WorkType;
                default:
                    return EquipmentSelectionSource.Principal;
            }
        }

        private static void CheckMandatoryCoverage(EquipmentResolutionContext context, EquipmentPlan plan)
        {
            foreach (EquipmentSet set in context.Sets.Where(set => set.Role == EquipmentSetRole.Mandatory))
            {
                foreach (CellRule rule in set.Cells)
                {
                    if (plan.ByCell.ContainsKey(rule.Cell))
                    {
                        continue;
                    }

                    plan.MandatoryUncovered.Add(rule.Cell);
                    plan.Conflicts.Add(new EquipmentConflict
                    {
                        Reason = EquipmentConflictReason.MandatoryUncovered,
                        Source = EquipmentSelectionSource.Mandatory,
                        SetId = set.Id,
                        Cell = rule.Cell
                    });
                }
            }
        }

        private static void AddInventory(EquipmentResolutionContext context, EquipmentPlan plan)
        {
            foreach (EquipmentSet set in OrderedSets(context))
            {
                foreach (InventoryTarget entry in set.Inventory)
                {
                    if (!plan.Inventory.ContainsKey(entry.DefName))
                    {
                        plan.Inventory[entry.DefName] = 0;
                    }
                    plan.Inventory[entry.DefName] += entry.Expected;
                }
            }
        }

        private static void ResolvePrimaryEquipment(EquipmentResolutionContext context, EquipmentPlan plan)
        {
            if (!string.IsNullOrWhiteSpace(context.Overrides.PrimaryEquipmentDefName))
            {
                plan.PrimaryEquipmentDefName = context.Overrides.PrimaryEquipmentDefName;
                plan.PrimaryEquipmentAlternatives.Add(context.Overrides.PrimaryEquipmentDefName);
                return;
            }

            bool primaryAssigned = false;
            foreach (EquipmentSet set in OrderedSets(context))
            {
                List<string> alternatives = set.PrimaryEquipmentAlternatives ?? new List<string>();
                if (alternatives.Count == 0)
                {
                    continue;
                }

                if (!primaryAssigned)
                {
                    plan.PrimaryEquipmentAlternatives.AddRange(alternatives);
                    plan.PrimaryEquipmentDefName = alternatives[0];
                    primaryAssigned = true;
                }
                else
                {
                    plan.Inventory.TryGetValue(alternatives[0], out int count);
                    plan.Inventory[alternatives[0]] = count + 1;
                }
            }
        }

        private static void ApplyInventoryOverrides(EquipmentResolutionContext context, EquipmentPlan plan)
        {
            foreach (KeyValuePair<string, int> entry in context.Overrides.Inventory)
            {
                plan.Inventory[entry.Key] = entry.Value;
            }
        }
    }
}
