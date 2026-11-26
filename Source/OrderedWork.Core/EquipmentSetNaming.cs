using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderedWork.Core
{
    public static class EquipmentSetNaming
    {
        /// <summary>
        /// Returns a name that is not present in existingNames, using "base 2",
        /// "base 3"... with case-insensitive comparison. The editor uses it to
        /// pre-fill New and Save As so the default is immediately valid.
        /// </summary>
        public static string UniqueName(string? baseName, IEnumerable<string>? existingNames)
        {
            string root = string.IsNullOrWhiteSpace(baseName) ? "Equipment set" : baseName.Trim();
            HashSet<string> existing = new HashSet<string>(
                (existingNames ?? Enumerable.Empty<string>())
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Select(name => name.Trim()),
                StringComparer.OrdinalIgnoreCase);
            if (!existing.Contains(root))
            {
                return root;
            }

            for (int i = 2; i < 1000; i++)
            {
                string candidate = root + " " + i;
                if (!existing.Contains(candidate))
                {
                    return candidate;
                }
            }

            string suffix = Guid.NewGuid().ToString("N");
            return root + " " + suffix[..6];
        }
    }
}
