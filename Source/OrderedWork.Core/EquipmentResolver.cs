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
        public Dictionary<string, int> InventoryFromSets { get; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> InventoryFromOverrides { get; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, InventoryRetentionMode> InventoryModes { get; } =
            new Dictionary<string, InventoryRetentionMode>(StringComparer.Ordinal);
        public List<InventoryPlanEntry> InventoryEntries { get; } =
            new List<InventoryPlanEntry>();
        public string? PrimaryEquipmentDefName { get; set; }
        public string? PrimaryOwnerSetId { get; set; }
        public List<string> PrimaryContributorSetIds { get; } = new List<string>();
        public Dictionary<string, List<string>> InventorySourceSets { get; } =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        public List<string> PrimaryEquipmentAlternatives { get; set; } = new List<string>();
        public List<EquipmentEntry> ExecutionOrder { get; set; } = new List<EquipmentEntry>();
        public Dictionary<ApparelSlotKey, EquipmentCellState> CellStates { get; } =
            new Dictionary<ApparelSlotKey, EquipmentCellState>();

        /// <summary>
        /// Reservations held by blue fallbacks. They are not painted yellow, but they
        /// still block later pieces and are reported when a hole names its cause.
        /// </summary>
        public Dictionary<ApparelSlotKey, string> HiddenReservations { get; } =
            new Dictionary<ApparelSlotKey, string>();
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
            ApplyForcedOverrides(context, plan, occupied, reservations);

            ApplySets(context, plan, occupied, reservations, EquipmentSetRole.Mandatory);
            CheckMandatoryCoverage(context, plan);
            ApplySets(context, plan, occupied, reservations, EquipmentSetRole.Emergency);
            ApplySets(context, plan, occupied, reservations, EquipmentSetRole.WorkType);
            ApplySets(context, plan, occupied, reservations, EquipmentSetRole.Principal);
            AddInventory(context, plan);
            ResolvePrimaryEquipment(context, plan);
            ApplyInventoryOverrides(context, plan);
            BuildInventoryEntries(context, plan);
            return plan;
        }

        private static void ApplySets(
            EquipmentResolutionContext context,
            EquipmentPlan plan,
            HashSet<ApparelSlotKey> occupied,
            Dictionary<ApparelSlotKey, EquipmentSelection> reservations,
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
                            if (selectedKind == EquipmentCellStateKind.Direct &&
                                (!plan.CellStates.TryGetValue(cell, out EquipmentCellState? existingReservation) ||
                                 existingReservation == null ||
                                 existingReservation.Kind == EquipmentCellStateKind.Hole))
                            {
                                plan.CellStates[cell] = new EquipmentCellState
                                {
                                    Kind = EquipmentCellStateKind.Interference,
                                    DefName = alternative.DefName
                                };
                            }
                            else if (selectedKind == EquipmentCellStateKind.Alternative &&
                                !plan.HiddenReservations.ContainsKey(cell))
                            {
                                plan.HiddenReservations[cell] = alternative.DefName;
                            }
                        }
                        selected = true;
                        break;
                    }

                    if (!selected && placementFailure)
                    {
                        MarkRuleCellHole(plan, rule, blocker);
                    }
                }
            }
        }

        private static void MarkRuleCellHole(EquipmentPlan plan, CellRule rule, string blocker)
        {
            CellAlternative? first = rule.Alternatives.OrderBy(value => value.Priority).FirstOrDefault();
            if (first == null)
            {
                return;
            }

            if (plan.CellStates.TryGetValue(rule.Cell, out EquipmentCellState? existing) &&
                existing != null &&
                (existing.Kind == EquipmentCellStateKind.Direct ||
                 existing.Kind == EquipmentCellStateKind.Alternative ||
                 existing.Kind == EquipmentCellStateKind.Interference))
            {
                return;
            }

            plan.CellStates[rule.Cell] = new EquipmentCellState
            {
                Kind = EquipmentCellStateKind.Hole,
                DefName = first.DefName,
                Blocker = blocker ?? ""
            };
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
                    if (!plan.CellStates.TryGetValue(cell, out EquipmentCellState? existingForced) ||
                        existingForced == null ||
                        existingForced.Kind == EquipmentCellStateKind.Hole)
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
                    plan.InventoryFromSets.TryGetValue(entry.DefName, out int setCount);
                    plan.InventoryFromSets[entry.DefName] = setCount + entry.Expected;
                    plan.Inventory.TryGetValue(entry.DefName, out int total);
                    plan.Inventory[entry.DefName] = total + entry.Expected;
                    if (!plan.InventorySourceSets.TryGetValue(entry.DefName,
                            out List<string>? sources))
                    {
                        sources = new List<string>();
                        plan.InventorySourceSets[entry.DefName] = sources;
                    }
                    if (!sources.Contains(set.Id))
                    {
                        sources.Add(set.Id);
                    }
                }
            }
        }

        private static void ResolvePrimaryEquipment(EquipmentResolutionContext context, EquipmentPlan plan)
        {
            string? forcedDef = string.IsNullOrWhiteSpace(
                context.Overrides.PrimaryEquipmentDefName)
                ? null : context.Overrides.PrimaryEquipmentDefName;
            bool primaryAssigned = false;
            if (forcedDef != null)
            {
                plan.PrimaryEquipmentDefName = forcedDef;
                plan.PrimaryEquipmentAlternatives.Add(forcedDef);
                primaryAssigned = true;
                // The forced Def may be a lower alternative of a tag; still
                // record the owner for tag coverage.
                foreach (EquipmentSet set in OrderedSets(context))
                {
                    if (set.PrimaryEquipmentAlternatives != null
                        && set.PrimaryEquipmentAlternatives.Contains(forcedDef))
                    {
                        plan.PrimaryOwnerSetId = set.Id;
                        break;
                    }
                }
                AddPrimaryInventoryDemand(plan, plan.PrimaryOwnerSetId ?? "forced",
                    forcedDef);
            }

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
                    plan.PrimaryOwnerSetId = set.Id;
                    primaryAssigned = true;
                    AddPrimaryInventoryDemand(plan, set.Id, alternatives[0]);
                    continue;
                }

                string firstAlternative = alternatives[0];
                if (string.Equals(firstAlternative, plan.PrimaryEquipmentDefName,
                    StringComparison.Ordinal))
                {
                    continue;
                }
                AddPrimaryInventoryDemand(plan, set.Id, firstAlternative);
            }
        }

        private static void AddPrimaryInventoryDemand(EquipmentPlan plan, string setId,
            string defName)
        {
            plan.InventoryFromSets.TryGetValue(defName, out int setCount);
            plan.InventoryFromSets[defName] = setCount + 1;
            plan.Inventory.TryGetValue(defName, out int count);
            plan.Inventory[defName] = count + 1;
            if (!plan.InventorySourceSets.TryGetValue(defName,
                    out List<string>? sources))
            {
                sources = new List<string>();
                plan.InventorySourceSets[defName] = sources;
            }
            if (!sources.Contains(setId))
            {
                sources.Add(setId);
            }
            if (!plan.PrimaryContributorSetIds.Contains(setId))
            {
                plan.PrimaryContributorSetIds.Add(setId);
            }
        }

        private static void ApplyInventoryOverrides(EquipmentResolutionContext context, EquipmentPlan plan)
        {
            foreach (KeyValuePair<string, int> entry in context.Overrides.Inventory)
            {
                if (context.Overrides.ForbiddenInventory.Contains(entry.Key))
                {
                    continue;
                }
                plan.Inventory.TryGetValue(entry.Key, out int setTotal);
                plan.Inventory[entry.Key] = Math.Max(0, setTotal + entry.Value);
                plan.InventoryFromOverrides[entry.Key] = entry.Value;
                plan.InventoryModes[entry.Key] = InventoryRetentionMode.Fixed;
            }
            foreach (string defName in context.Overrides.ForbiddenInventory)
            {
                plan.Inventory.TryGetValue(defName, out int setTotal);
                plan.Inventory[defName] = 0;
                plan.InventoryFromOverrides[defName] = -setTotal;
            }
        }

        private static void BuildInventoryEntries(EquipmentResolutionContext context,
            EquipmentPlan plan)
        {
            foreach (string defName in plan.Inventory.Keys.OrderBy(value => value,
                StringComparer.Ordinal))
            {
                plan.Inventory.TryGetValue(defName, out int target);
                plan.InventoryFromSets.TryGetValue(defName, out int fromSets);
                plan.InventoryFromOverrides.TryGetValue(defName, out int delta);
                plan.InventoryEntries.Add(new InventoryPlanEntry
                {
                    DefName = defName,
                    FromSets = fromSets,
                    Delta = delta,
                    Target = target,
                    Mode = InventoryRetentionMode.Fixed,
                    Forbidden = context.Overrides.ForbiddenInventory.Contains(defName),
                    SourceSetIds = plan.InventorySourceSets.TryGetValue(defName,
                        out List<string>? sourceSetIds)
                        ? new List<string>(sourceSetIds)
                        : new List<string>()
                });
            }
        }
    }
}
