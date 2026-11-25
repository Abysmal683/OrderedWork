using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Services;
using RimWorld;
using Verse;

namespace OrderedWork.UI
{
    internal enum EquipmentCellStateKind
    {
        None = 0,
        Direct = 1,
        Interference = 2,
        Conflict = 3
    }

    internal sealed class EquipmentCellState
    {
        public EquipmentCellStateKind Kind;
        public string DefName = "";
        public string Blocker = "";
    }

    /// <summary>
    /// Single effective plan: cells in execution order, first alternative, first-wins
    /// with the game's apparel compatibility rule. Direct coverage, interference and
    /// conflicts are exposed per cell for the summary and the persistent cell colors.
    /// </summary>
    internal sealed class EquipmentEffectivePlan
    {
        internal sealed class Item
        {
            public string DefName = "";
            public ThingDef Def = null!;
            public ThingDef? Stuff;
            public List<ApparelSlotKey> Cells = new List<ApparelSlotKey>();
            public List<ApparelSlotKey> BlockedCells = new List<ApparelSlotKey>();
        }

        public List<Item> Items { get; } = new List<Item>();

        public Dictionary<ApparelSlotKey, EquipmentCellState> Cells { get; } =
            new Dictionary<ApparelSlotKey, EquipmentCellState>();

        public static EquipmentEffectivePlan Build(EquipmentSet? set, EquipmentCatalogSnapshot? catalog)
        {
            EquipmentEffectivePlan plan = new EquipmentEffectivePlan();
            if (set == null || catalog == null)
            {
                return plan;
            }

            BodyDef body = catalog.Body;
            List<CellRule> rules = OrderedRules(set);
            HashSet<string> selected = new HashSet<string>(StringComparer.Ordinal);
            List<ThingDef> selectedDefs = new List<ThingDef>();
            foreach (CellRule rule in rules)
            {
                if (rule.Alternatives.Count == 0)
                {
                    continue;
                }

                bool covered = false;
                string? blockedDef = null;
                string? blockedBlocker = null;
                foreach (CellAlternative alternative in rule.Alternatives.OrderBy(value => value.Priority))
                {
                    string defName = alternative.DefName;
                    if (selected.Contains(defName))
                    {
                        covered = true;
                        break;
                    }
                    if (!catalog.Footprints.TryGetValue(defName, out ApparelFootprint? footprint))
                    {
                        continue;
                    }
                    ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                    if (def == null || def.apparel == null)
                    {
                        continue;
                    }

                    ThingDef? blocker = selectedDefs.FirstOrDefault(value =>
                        !ApparelUtility.CanWearTogether(def, value, body));
                    if (blocker != null)
                    {
                        MarkConflict(plan, footprint, defName, blocker.defName);
                        if (blockedDef == null)
                        {
                            blockedDef = defName;
                            blockedBlocker = blocker.defName;
                        }
                        continue;
                    }

                    EquipmentCellState? occupant = footprint.Cells
                        .Select(cell => plan.Cells.TryGetValue(cell, out EquipmentCellState? state) ? state : null)
                        .FirstOrDefault(state => state != null && state.Kind == EquipmentCellStateKind.Direct);
                    if (occupant != null)
                    {
                        MarkConflict(plan, footprint, defName, occupant.DefName);
                        if (blockedDef == null)
                        {
                            blockedDef = defName;
                            blockedBlocker = occupant.DefName;
                        }
                        continue;
                    }

                    Item item = new Item
                    {
                        DefName = defName,
                        Def = def,
                        Stuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null
                    };
                    item.Cells.AddRange(footprint.Cells);
                    item.BlockedCells.AddRange(footprint.BlockedCells);
                    plan.Items.Add(item);
                    selected.Add(defName);
                    selectedDefs.Add(def);
                    foreach (ApparelSlotKey cell in footprint.Cells)
                    {
                        if (plan.Cells.TryGetValue(cell, out EquipmentCellState? existing)
                            && existing != null && existing.Kind == EquipmentCellStateKind.Conflict)
                        {
                            continue;
                        }
                        plan.Cells[cell] = new EquipmentCellState
                        {
                            Kind = EquipmentCellStateKind.Direct,
                            DefName = defName
                        };
                    }
                    foreach (ApparelSlotKey cell in footprint.BlockedCells)
                    {
                        if (!plan.Cells.ContainsKey(cell))
                        {
                            plan.Cells[cell] = new EquipmentCellState
                            {
                                Kind = EquipmentCellStateKind.Interference,
                                DefName = defName
                            };
                        }
                    }
                    covered = true;
                    break;
                }

                if (!covered && !string.IsNullOrWhiteSpace(blockedDef))
                {
                    plan.Cells[rule.Cell] = new EquipmentCellState
                    {
                        Kind = EquipmentCellStateKind.Conflict,
                        DefName = blockedDef,
                        Blocker = blockedBlocker ?? ""
                    };
                }
            }
            return plan;
        }

        private static void MarkConflict(EquipmentEffectivePlan plan, ApparelFootprint footprint,
            string defName, string blocker)
        {
            foreach (ApparelSlotKey cell in footprint.Cells)
            {
                if (plan.Cells.TryGetValue(cell, out EquipmentCellState? existing)
                    && existing != null && existing.Kind == EquipmentCellStateKind.Conflict)
                {
                    continue;
                }
                plan.Cells[cell] = new EquipmentCellState
                {
                    Kind = EquipmentCellStateKind.Conflict,
                    DefName = defName,
                    Blocker = blocker
                };
            }
        }

        private static List<CellRule> OrderedRules(EquipmentSet set)
        {
            List<CellRule> rules = new List<CellRule>();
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
                        rules.Add(rule);
                    }
                }
            }
            foreach (CellRule rule in set.Cells)
            {
                if (seen.Add(rule.Cell))
                {
                    rules.Add(rule);
                }
            }
            return rules;
        }
    }
}
