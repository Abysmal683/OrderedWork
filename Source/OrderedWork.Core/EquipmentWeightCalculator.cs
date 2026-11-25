using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    /// <summary>
    /// Approximate expected gear weight. It is intentionally approximate and never
    /// blocks equipment: first alternative per cell, first weapon and inventory counts.
    /// </summary>
    public static class EquipmentWeightCalculator
    {
        public static float ExpectedWeight(EquipmentSet? set, Func<string, float> massOf)
        {
            if (set == null || massOf == null)
            {
                return 0f;
            }

            float total = 0f;
            foreach (CellRule rule in set.Cells ?? new List<CellRule>())
            {
                if (rule?.Alternatives == null || rule.Alternatives.Count == 0)
                {
                    continue;
                }
                CellAlternative first = rule.Alternatives.OrderBy(value => value.Priority).First();
                total += Math.Max(0f, massOf(first.DefName));
            }

            string? weapon = (set.PrimaryEquipmentAlternatives ?? new List<string>()).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(weapon))
            {
                total += Math.Max(0f, massOf(weapon));
            }

            foreach (InventoryTarget target in set.Inventory ?? new List<InventoryTarget>())
            {
                if (target == null || string.IsNullOrWhiteSpace(target.DefName) || target.Expected <= 0)
                {
                    continue;
                }
                total += Math.Max(0f, massOf(target.DefName)) * target.Expected;
            }

            return total;
        }
    }
}
