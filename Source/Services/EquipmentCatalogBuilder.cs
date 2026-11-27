using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using RimWorld;
using Verse;

namespace OrderedWork.Services
{
    internal sealed class EquipmentCatalogSnapshot
    {
        public BodyDef Body { get; set; } = BodyDefOf.Human;
        public Dictionary<string, ApparelFootprint> Footprints { get; } =
            new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal);
        public HashSet<string> AllowedApparel { get; } =
            new HashSet<string>(StringComparer.Ordinal);
        public List<ApparelSlotKey> Cells { get; } = new List<ApparelSlotKey>();
    }

    /// <summary>
    /// Read-only RimWorld adapter for the dynamic apparel cell catalog.
    /// </summary>
    internal static class EquipmentCatalogBuilder
    {
        private const int MaxCacheEntries = 32;

        private static readonly Dictionary<string, EquipmentCatalogSnapshot> cache =
            new Dictionary<string, EquipmentCatalogSnapshot>(StringComparer.Ordinal);
        private static readonly Queue<string> cacheOrder = new Queue<string>();

        public static void Invalidate()
        {
            cache.Clear();
            cacheOrder.Clear();
        }

        private static string PolicySignature(ApparelPolicy? policy)
        {
            if (policy?.filter == null)
            {
                return "all";
            }

            ulong hash = 1469598103934665603UL;
            int count = 0;
            foreach (ThingDef def in policy.filter.AllowedThingDefs)
            {
                if (def == null)
                {
                    continue;
                }
                hash ^= (ulong)StringComparer.Ordinal.GetHashCode(def.defName);
                count++;
            }
            return policy.id + "|" + count + "|" + hash.ToString("X16");
        }

        public static EquipmentCatalogSnapshot Build(Pawn? pawn)
        {
            BodyDef body = pawn?.RaceProps?.body ?? BodyDefOf.Human;
            ApparelPolicy? policy = pawn?.outfits?.CurrentApparelPolicy;
            HashSet<string> extraAllowed = new HashSet<string>(StringComparer.Ordinal);
            foreach (Apparel apparel in pawn?.apparel?.WornApparel ?? new List<Apparel>())
            {
                if (apparel?.def != null)
                {
                    extraAllowed.Add(apparel.def.defName);
                }
            }
            foreach (Apparel apparel in pawn?.outfits?.forcedHandler?.ForcedApparel ?? new List<Apparel>())
            {
                if (apparel?.def != null)
                {
                    extraAllowed.Add(apparel.def.defName);
                }
            }
            string key = body.defName + "|" + PolicySignature(policy) + "|"
                + string.Join(",", extraAllowed.OrderBy(value => value, StringComparer.Ordinal));
            if (cache.TryGetValue(key, out EquipmentCatalogSnapshot? cached))
            {
                return cached;
            }

            EquipmentCatalogSnapshot snapshot = new EquipmentCatalogSnapshot { Body = body };
            HashSet<ApparelSlotKey> cells = new HashSet<ApparelSlotKey>();

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def == null || !def.IsApparel || def.apparel == null)
                {
                    continue;
                }

                if (policy != null && policy.filter != null && !policy.filter.Allows(def)
                    && !extraAllowed.Contains(def.defName))
                {
                    continue;
                }

                ApparelFootprint footprint = new ApparelFootprint { DefName = def.defName };
                foreach (BodyPartGroupDef group in def.apparel.bodyPartGroups ?? new List<BodyPartGroupDef>())
                {
                    foreach (ApparelLayerDef layer in def.apparel.layers ?? new List<ApparelLayerDef>())
                    {
                        ApparelSlotKey cell = new ApparelSlotKey(body.defName, group.defName, layer.defName);
                        if (cell.IsValid)
                        {
                            footprint.Cells.Add(cell);
                        }
                    }
                }
                foreach (BodyPartGroupDef group in def.apparel.GetInterferingBodyPartGroups(body)
                    ?? new BodyPartGroupDef[0])
                {
                    foreach (ApparelLayerDef layer in def.apparel.layers ?? new List<ApparelLayerDef>())
                    {
                        ApparelSlotKey cell = new ApparelSlotKey(body.defName, group.defName, layer.defName);
                        if (cell.IsValid && !footprint.Cells.Contains(cell))
                        {
                            footprint.BlockedCells.Add(cell);
                        }
                    }
                }

                if (footprint.Cells.Count == 0)
                {
                    continue;
                }

                footprint.Normalize();
                foreach (ApparelSlotKey cell in footprint.AllCells)
                {
                    cells.Add(cell);
                }
                snapshot.Footprints[footprint.DefName] = footprint;
                snapshot.AllowedApparel.Add(def.defName);
            }

            snapshot.Cells.AddRange(cells
                .OrderBy(cell => cell.BodyPartGroupDefName, StringComparer.Ordinal)
                .ThenBy(cell => cell.ApparelLayerDefName, StringComparer.Ordinal));
            while (cache.Count >= MaxCacheEntries && cacheOrder.Count > 0)
            {
                cache.Remove(cacheOrder.Dequeue());
            }
            cache[key] = snapshot;
            cacheOrder.Enqueue(key);
            return snapshot;
        }
    }
}
