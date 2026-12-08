using System;
using System.Collections.Generic;
using OrderedWork.Services;
using Verse;

namespace OrderedWork.Data
{
    /// <summary>
    /// Save-scoped store of per-pawn work orders. Kept small: one entry per pawn
    /// that the player has actually edited.
    /// </summary>
    public class OrderedWorkGameComponent : GameComponent
    {
        public List<PawnWorkOrder> entries = new List<PawnWorkOrder>();
        public List<DressingAnchorSettings> dressingAnchors = new List<DressingAnchorSettings>();
        public bool initialized;

        // RimWorld instantiates GameComponents with Activator.CreateInstance(type, game),
        // so the subclass must expose a (Game) constructor. Verse.GameComponent itself only
        // has a protected parameterless constructor, so it is called implicitly here.
        public OrderedWorkGameComponent(Game game) : base()
        {
            HourFocusService.Reset();
            ActiveWorkService.Reset();
            EquipmentCatalogBuilder.Invalidate();
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            EquipmentCatalogBuilder.Invalidate();
            DressingAnchorService.Reconcile(this);
            RevalidateHiddenLayer();
        }

        public override void StartedNewGame()
        {
            base.StartedNewGame();
            EquipmentCatalogBuilder.Invalidate();
            RevalidateHiddenLayer();
        }

        private static void RevalidateHiddenLayer()
        {
            HiddenWorkTypeService.Invalidate();
            WorkOrderService.InvalidateAvailableWorkTypes();
            if (Find.Maps == null)
            {
                return;
            }
            foreach (Map map in Find.Maps)
            {
                if (map == null || map.mapPawns == null)
                {
                    continue;
                }
                foreach (Pawn pawn in map.mapPawns.FreeColonists)
                {
                    HiddenWorkTypeService.RefreshPawn(pawn);
                }
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref entries, "entries", LookMode.Deep);
            Scribe_Collections.Look(ref dressingAnchors, "dressingAnchors", LookMode.Deep);
            Scribe_Values.Look(ref initialized, "initialized", false);

            if (Scribe.mode == LoadSaveMode.LoadingVars && entries == null)
            {
                entries = new List<PawnWorkOrder>();
            }
            if (Scribe.mode == LoadSaveMode.LoadingVars && dressingAnchors == null)
            {
                dressingAnchors = new List<DressingAnchorSettings>();
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                Cleanup();
            }
        }

        /// <summary>
        /// Initializes the colony as soon as a map exists, even if the vanilla Work tab is
        /// opened first. Idempotent: EnsureColonyInitialized returns once initialized is set.
        /// </summary>
        public override void GameComponentTick()
        {
            if (!initialized && Find.CurrentMap != null)
            {
                WorkOrderService.EnsureColonyInitialized();
            }
            if (Find.TickManager != null && Find.TickManager.TicksGame % 2500 == 0)
            {
                HourFocusService.OnHourBoundary();
                DressingAnchorService.PruneMissingMaps();
            }
            EquipmentTransferTracker.Tick();
        }

        public PawnWorkOrder? GetEntry(Pawn? pawn)
        {
            if (pawn == null || entries == null)
            {
                return null;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                PawnWorkOrder entry = entries[i];
                if (entry != null && entry.pawn == pawn)
                {
                    return entry;
                }
            }
            return null;
        }

        public PawnWorkOrder? GetOrCreateEntry(Pawn? pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            PawnWorkOrder? entry = GetEntry(pawn);
            if (entry == null)
            {
                entry = new PawnWorkOrder { pawn = pawn, pawnId = pawn.GetUniqueLoadID() };
                if (entries == null)
                {
                    entries = new List<PawnWorkOrder>();
                }
                entries.Add(entry);
            }
            entry.NormalizePolicy();
            return entry;
        }

        public void SetOrder(Pawn pawn, List<string> order)
        {
            if (pawn == null)
            {
                return;
            }
            if (entries == null)
            {
                entries = new List<PawnWorkOrder>();
            }

            PawnWorkOrder? entry = GetEntry(pawn);
            if (entry == null)
            {
                entry = new PawnWorkOrder { pawn = pawn };
                entries.Add(entry);
            }
            entry.workTypeOrder = order != null ? new List<string>(order) : new List<string>();
            entry.orderVersion++;
        }

        /// <summary>
        /// Drops null entries and entries whose pawn was destroyed. Dead (but not destroyed)
        /// pawns keep their order so a resurrection can reapply it.
        /// </summary>
        public void Cleanup()
        {
            HourFocusService.Reset();
            ActiveWorkService.Reset();
            EquipmentCatalogBuilder.Invalidate();
            DressingAnchorService.Reconcile(this);
            if (entries == null)
            {
                return;
            }
            bool keepDestroyed = OrderedWorkMod.Settings != null
                && OrderedWorkMod.Settings.keepDestroyedPawnOrders;
            entries.RemoveAll(e =>
                e == null ||
                e.pawn == null ||
                (!keepDestroyed && e.pawn.Destroyed));
        }

        /// <summary>
        /// Returns the live component, creating one if the game did not auto-register it.
        /// Returns null (and logs) only when no game is loaded or creation fails.
        /// </summary>
        public static OrderedWorkGameComponent GetOrCreate()
        {
            if (Current.Game == null)
            {
                return null!;
            }

            OrderedWorkGameComponent component = Current.Game.GetComponent<OrderedWorkGameComponent>();
            if (component != null)
            {
                return component;
            }

            try
            {
                component = new OrderedWorkGameComponent(Current.Game);
                Current.Game.components.Add(component);
                return component;
            }
            catch (Exception ex)
            {
                Log.Error("[Ordered Work] Could not create OrderedWorkGameComponent: " + ex);
                return null!;
            }
        }
    }
}
