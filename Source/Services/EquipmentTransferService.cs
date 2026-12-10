using RimWorld;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>
    /// Safe item handoff between worn/equipped/inventory/ground. Job drivers must
    /// not lose an item when storage is full or the map is absent.
    /// </summary>
    internal static class EquipmentTransferService
    {
        internal static bool StoreCurrentPrimary(Pawn pawn, ThingWithComps current)
        {
            if (current == null) return true;
            pawn.equipment.Remove(current);
            if (current.Spawned) current.DeSpawn();
            if (StoreOrDrop(pawn, current, forbidWhenDropped: false))
            {
                return true;
            }
            pawn.equipment.AddEquipment(current);
            return false;
        }

        internal static bool StoreOldApparel(Pawn pawn, Apparel old, bool store)
        {
            if (store)
            {
                pawn.apparel.Remove(old);
                if (pawn.inventory.innerContainer.TryAdd(old)) return true;
                if (pawn.MapHeld != null
                    && GenPlace.TryPlaceThing(old, pawn.PositionHeld, pawn.MapHeld,
                        ThingPlaceMode.Near))
                {
                    ForbidUtility.SetForbidden(old, true, false);
                    EquipmentDiagnostics.Log("[OrderedWork][StoreOldApparel] store=True "
                        + "fell back to ground pawn=" + pawn.LabelShort
                        + " apparel=" + old.LabelShort
                        + " (inventory full / no room)");
                    return true;
                }
                if (pawn.inventory.innerContainer.TryAdd(old)) return true;
                pawn.apparel.Wear(old, dropReplacedApparel: false);
                return false;
            }

            bool forbid = pawn.Faction != null
                && pawn.Faction.HostileTo(Faction.OfPlayer);
            if (!pawn.apparel.TryDrop(old, out _, pawn.PositionHeld, forbid))
            {
                Log.Error("[Ordered Work] Could not drop replaced apparel " + old);
            }
            return true;
        }

        internal static void ReturnApparel(Pawn pawn, Apparel apparel)
        {
            if (apparel == null || apparel.Spawned) return;
            if (pawn.inventory?.innerContainer?.TryAdd(apparel) == true) return;
            if (pawn.MapHeld != null)
            {
                GenPlace.TryPlaceThing(apparel, pawn.PositionHeld, pawn.MapHeld,
                    ThingPlaceMode.Near);
            }
        }

        private static bool StoreOrDrop(Pawn pawn, Thing thing, bool forbidWhenDropped)
        {
            if (pawn.inventory?.innerContainer?.TryAdd(thing) == true) return true;
            if (pawn.MapHeld == null) return false;
            bool placed = GenPlace.TryPlaceThing(thing, pawn.PositionHeld,
                pawn.MapHeld, ThingPlaceMode.Near);
            if (placed && forbidWhenDropped)
            {
                ForbidUtility.SetForbidden(thing, true, false);
            }
            return placed;
        }
    }
}