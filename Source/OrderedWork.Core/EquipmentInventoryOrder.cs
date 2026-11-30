using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    /// <summary>
    /// Composes the persisted Required-inventory order. Saved entries keep their
    /// positions; custom override entries are appended first and set entries last.
    /// </summary>
    public static class EquipmentInventoryOrder
    {
        public static List<string> Normalize(IEnumerable<string>? order)
        {
            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string value in order ?? Enumerable.Empty<string>())
            {
                string defName = (value ?? "").Trim();
                if (defName.Length > 0 && seen.Add(defName))
                {
                    result.Add(defName);
                }
            }
            return result;
        }

        public static List<string> Merge(
            IEnumerable<string>? saved,
            IEnumerable<string>? overrideDefs,
            IEnumerable<string>? setDefs,
            IEnumerable<string>? activeDefs)
        {
            List<string> active = Normalize(activeDefs);
            HashSet<string> activeSet = new HashSet<string>(active, StringComparer.Ordinal);
            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            AppendSaved(saved, activeSet, result, seen);
            AppendSource(overrideDefs, activeSet, result, seen);
            AppendSource(setDefs, activeSet, result, seen);
            // Keep a plan entry even if its source list was incomplete.
            AppendSource(active, activeSet, result, seen);
            return result;
        }

        public static List<InventoryPlanEntry> OrderEntries(
            IEnumerable<InventoryPlanEntry> entries, IEnumerable<string>? order)
        {
            Dictionary<string, InventoryPlanEntry> byDef =
                new Dictionary<string, InventoryPlanEntry>(StringComparer.Ordinal);
            foreach (InventoryPlanEntry entry in entries ?? Enumerable.Empty<InventoryPlanEntry>())
            {
                if (entry != null && !string.IsNullOrWhiteSpace(entry.DefName))
                {
                    byDef[entry.DefName] = entry;
                }
            }

            List<InventoryPlanEntry> result = new List<InventoryPlanEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string defName in Normalize(order))
            {
                if (byDef.TryGetValue(defName, out InventoryPlanEntry? entry)
                    && seen.Add(defName))
                {
                    result.Add(entry);
                }
            }
            foreach (KeyValuePair<string, InventoryPlanEntry> pair in byDef
                .OrderBy(value => value.Key, StringComparer.Ordinal))
            {
                if (seen.Add(pair.Key))
                {
                    result.Add(pair.Value);
                }
            }
            return result;
        }

        private static void AppendSaved(IEnumerable<string>? saved, HashSet<string> active,
            List<string> result, HashSet<string> seen)
        {
            foreach (string defName in Normalize(saved))
            {
                if (active.Contains(defName) && seen.Add(defName))
                {
                    result.Add(defName);
                }
            }
        }

        private static void AppendSource(IEnumerable<string>? source, HashSet<string> active,
            List<string> result, HashSet<string> seen)
        {
            foreach (string defName in Normalize(source))
            {
                if (active.Contains(defName) && seen.Add(defName))
                {
                    result.Add(defName);
                }
            }
        }
    }
}
