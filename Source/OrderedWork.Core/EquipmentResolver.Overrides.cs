using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    public static partial class EquipmentResolver
    {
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

                AddPrimaryInventoryDemand(plan, set.Id, alternatives[0]);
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