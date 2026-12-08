using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    public static partial class EquipmentResolver
    {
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

    }
}