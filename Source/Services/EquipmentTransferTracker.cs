using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace OrderedWork.Services
{
    /// <summary>
    /// Completes a requested inventory transfer after the vanilla removal/drop job
    /// has actually ended. It never mutates a worn/equipped item immediately.
    /// </summary>
    internal static class EquipmentTransferTracker
    {
        private sealed class Transfer
        {
            public System.WeakReference<Pawn> Pawn = null!;
            public System.WeakReference<Thing> Thing = null!;
            public bool ToInventory;
            public EquipmentAnchor? Anchor;
            public int ExpireTick;
        }

        private static readonly List<Transfer> transfers = new List<Transfer>();

        public static void Register(Pawn? pawn, Thing? thing, bool toInventory,
            EquipmentAnchor? anchor = null)
        {
            if (pawn == null || thing == null || pawn.Map == null || Find.TickManager == null)
            {
                return;
            }
            transfers.Add(new Transfer
            {
                Pawn = new System.WeakReference<Pawn>(pawn),
                Thing = new System.WeakReference<Thing>(thing),
                ToInventory = toInventory,
                Anchor = anchor,
                ExpireTick = Find.TickManager.TicksGame + 1800
            });
        }

        public static void Tick()
        {
            if (transfers.Count == 0)
            {
                return;
            }
            int tick = Find.TickManager?.TicksGame ?? 0;
            for (int i = transfers.Count - 1; i >= 0; i--)
            {
                Transfer transfer = transfers[i];
                if (!transfer.Pawn.TryGetTarget(out Pawn? pawn) || pawn == null
                    || pawn.Dead || pawn.Map == null
                    || !transfer.Thing.TryGetTarget(out Thing? thing) || thing == null
                    || thing.Destroyed || tick >= transfer.ExpireTick)
                {
                    transfers.RemoveAt(i);
                    continue;
                }

                if (!transfer.ToInventory)
                {
                    transfers.RemoveAt(i);
                    continue;
                }

                if (thing.ParentHolder is Pawn_InventoryTracker)
                {
                    transfers.RemoveAt(i);
                    continue;
                }

                bool stillWorn = thing is Apparel apparel && apparel.Wearer != null;
                bool stillEquipped = thing is ThingWithComps equipment
                    && equipment.ParentHolder is Pawn_EquipmentTracker;
                if (stillWorn || stillEquipped)
                {
                    continue;
                }

                if (pawn.inventory?.innerContainer == null)
                {
                    transfers.RemoveAt(i);
                    continue;
                }

                if (!thing.Spawned)
                {
                    transfers.RemoveAt(i);
                    continue;
                }

                thing.DeSpawn();
                if (pawn.inventory.innerContainer.TryAdd(thing))
                {
                    transfers.RemoveAt(i);
                    continue;
                }

                if (transfer.Anchor != null
                    && TryStoreInAnchor(transfer.Anchor, thing))
                {
                    transfers.RemoveAt(i);
                    continue;
                }

                IntVec3 dropCell = transfer.Anchor?.Position ?? pawn.PositionHeld;
                GenPlace.TryPlaceThing(thing, dropCell, pawn.MapHeld,
                    ThingPlaceMode.Near);
                transfers.RemoveAt(i);
            }
        }

        private static bool TryStoreInAnchor(EquipmentAnchor anchor, Thing thing)
        {
            if (anchor == null || thing == null) return false;
            if (anchor.Thing is Building_OutfitStand stand
                && thing is Apparel apparel)
            {
                return stand.AddApparel(apparel);
            }
            if (anchor.Thing is IThingHolder holder
                && holder.GetDirectlyHeldThings()?.TryAdd(thing, false) == true)
            {
                return true;
            }
            if (anchor.Zone is Zone_Stockpile stockpile
                && stockpile.Accepts(thing))
            {
                return GenPlace.TryPlaceThing(thing, anchor.Position,
                    thing.MapHeld, ThingPlaceMode.Near);
            }
            return false;
        }
        public static void Clear()
        {
            transfers.Clear();
        }
    }
}
