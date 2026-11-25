using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    /// <summary>
    /// Approximate expected gear weight. The caller passes the effective apparel
    /// defNames (already resolved by the summary plan), the first weapon and the
    /// planned inventory; every unique apparel item counts once.
    /// </summary>
    public static class EquipmentWeightCalculator
    {
        public static float ExpectedWeight(IEnumerable<string>? apparelDefNames, string? weaponDefName,
            IEnumerable<InventoryTarget>? inventory, Func<string, float> massOf)
        {
            if (massOf == null)
            {
                return 0f;
            }

            float total = 0f;
            foreach (string defName in (apparelDefNames ?? Enumerable.Empty<string>())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.Ordinal))
            {
                total += Math.Max(0f, massOf(defName));
            }

            if (!string.IsNullOrWhiteSpace(weaponDefName))
            {
                total += Math.Max(0f, massOf(weaponDefName));
            }

            foreach (InventoryTarget target in inventory ?? Enumerable.Empty<InventoryTarget>())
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
