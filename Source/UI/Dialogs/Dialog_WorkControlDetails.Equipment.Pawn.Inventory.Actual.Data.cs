using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
        private sealed class InventoryEntry
        {
            public Thing Thing = null!;
            public int Count;
            public string Key = "";
            public bool Carried;

            public bool IsWeapon => Thing is ThingWithComps comp
                && comp.def.equipmentType == EquipmentType.Primary;
        }

        private List<InventoryEntry> GetInventoryEntries()
        {
            Dictionary<string, InventoryEntry> result =
                new Dictionary<string, InventoryEntry>(StringComparer.Ordinal);
            IEnumerable<Thing> inventoryThings = pawn.inventory?.innerContainer
                ?? Enumerable.Empty<Thing>();
            foreach (Thing thing in inventoryThings)
            {
                AddInventoryEntry(result, thing, false);
            }
            Thing? carried = pawn.carryTracker?.CarriedThing;
            if (carried != null)
            {
                AddInventoryEntry(result, carried, true);
            }
            return result.Values
                .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .ToList();
        }

        private static void AddInventoryEntry(Dictionary<string, InventoryEntry> result,
            Thing? thing, bool carried)
        {
            if (thing == null || thing.Destroyed)
            {
                return;
            }
            string quality = thing.TryGetQuality(out QualityCategory value)
                ? QualityUtility.GetLabel(value)
                : "";
            string identity = thing.def.defName + "|" + (thing.Stuff?.defName ?? "") + "|"
                + quality + "|" + (thing.def.stackLimit > 1
                    ? "stack|" + thing.HitPoints
                    : "thing|" + thing.thingIDNumber)
                + "|" + (carried ? "carried" : "inventory");
            if (result.TryGetValue(identity, out InventoryEntry? entry))
            {
                entry.Count += thing.stackCount;
                return;
            }
            result[identity] = new InventoryEntry
            {
                Thing = thing,
                Count = thing.stackCount,
                Key = identity,
                Carried = carried
            };
        }
    }
}
