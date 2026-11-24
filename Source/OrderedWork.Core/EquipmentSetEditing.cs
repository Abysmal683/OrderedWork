using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    /// <summary>
    /// Pure set editing operations. A footprint is the source of truth: adding or
    /// removing an apparel item updates every covered cell local list.
    /// </summary>
    public static class EquipmentSetEditing
    {
        public static bool AddByFootprint(EquipmentSet? set, ApparelFootprint? footprint)
        {
            if (set == null || footprint == null || string.IsNullOrWhiteSpace(footprint.DefName))
            {
                return false;
            }

            footprint.Normalize();
            if (footprint.Cells.Count == 0)
            {
                return false;
            }

            bool changed = false;
            foreach (ApparelSlotKey cell in footprint.Cells)
            {
                CellRule? rule = set.Cells.FirstOrDefault(value => value.Cell == cell);
                if (rule == null)
                {
                    rule = new CellRule { Cell = cell };
                    set.Cells.Add(rule);
                }

                if (rule.Alternatives.Any(value =>
                    string.Equals(value.DefName, footprint.DefName, StringComparison.Ordinal)))
                {
                    continue;
                }

                rule.Alternatives.Add(new CellAlternative
                {
                    DefName = footprint.DefName,
                    Priority = rule.Alternatives.Count
                });
                changed = true;
            }

            return changed;
        }

        public static bool RemoveByFootprint(EquipmentSet? set, string? defName, ApparelFootprint? footprint)
        {
            if (set == null || string.IsNullOrWhiteSpace(defName) || footprint == null)
            {
                return false;
            }

            footprint.Normalize();
            bool changed = false;
            foreach (ApparelSlotKey cell in footprint.Cells)
            {
                CellRule? rule = set.Cells.FirstOrDefault(value => value.Cell == cell);
                if (rule == null)
                {
                    continue;
                }

                int removed = rule.Alternatives.RemoveAll(value =>
                    string.Equals(value.DefName, defName, StringComparison.Ordinal));
                if (removed > 0)
                {
                    changed = true;
                    NormalizePriorities(rule);
                }

                if (rule.Alternatives.Count == 0)
                {
                    set.Cells.Remove(rule);
                }
            }

            return changed;
        }

        public static bool MoveCell(EquipmentSet? set, ApparelSlotKey cell, int targetIndex)
        {
            if (set == null)
            {
                return false;
            }

            int current = set.Cells.FindIndex(value => value != null && value.Cell == cell);
            if (current < 0)
            {
                return false;
            }

            int target = Math.Clamp(targetIndex, 0, set.Cells.Count - 1);
            if (current == target)
            {
                return false;
            }

            CellRule moving = set.Cells[current];
            set.Cells.RemoveAt(current);
            set.Cells.Insert(target, moving);
            return true;
        }

        public static bool MoveAlternative(CellRule? rule, string? defName, int targetIndex)
        {
            if (rule == null || string.IsNullOrWhiteSpace(defName))
            {
                return false;
            }

            List<CellAlternative> ordered = rule.Alternatives
                .OrderBy(value => value.Priority)
                .ToList();
            int current = ordered.FindIndex(value =>
                string.Equals(value.DefName, defName, StringComparison.Ordinal));
            if (current < 0)
            {
                return false;
            }

            int target = Math.Clamp(targetIndex, 0, ordered.Count - 1);
            if (current == target)
            {
                return false;
            }

            CellAlternative moving = ordered[current];
            ordered.RemoveAt(current);
            ordered.Insert(target, moving);
            for (int index = 0; index < ordered.Count; index++)
            {
                ordered[index].Priority = index;
            }
            rule.Alternatives = ordered;
            return true;
        }

        public static void NormalizePriorities(CellRule rule)
        {
            if (rule?.Alternatives == null)
            {
                return;
            }

            List<CellAlternative> ordered = rule.Alternatives
                .OrderBy(value => value.Priority)
                .ToList();
            for (int index = 0; index < ordered.Count; index++)
            {
                ordered[index].Priority = index;
            }
            rule.Alternatives = ordered;
        }
    }
}
