using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using OrderedWork.Data;
using OrderedWork.Services;
using RimWorld;
using UnityEngine;
using Verse;
using OrderedWork.UI.Layout;

namespace OrderedWork.UI
{
    internal static partial class WorkControlRows
    {
        internal static Action<Pawn, WorkTypeDef, StringBuilder>? PawnSpecificOverrideHook { get; set; }

        internal sealed class LaneData
        {
            public readonly List<WorkTypeDef> types = new List<WorkTypeDef>();
            public readonly List<string> ids = new List<string>();
        }

        private sealed class LaneCache
        {
            public int Version;
            public int Tick;
            public LaneData? Data;
        }

        private static ConditionalWeakTable<Pawn, LaneCache> laneCache = new ConditionalWeakTable<Pawn, LaneCache>();
        private static Game? cachedGame;

        internal static LaneData BuildLane(Pawn pawn)
        {
            if (cachedGame != Current.Game)
            {
                laneCache = new ConditionalWeakTable<Pawn, LaneCache>();
                cachedGame = Current.Game;
            }

            OrderedWorkGameComponent component = OrderedWorkGameComponent.GetOrCreate();
            PawnWorkOrder? entry = component != null ? component.GetEntry(pawn) : null;
            int version = entry != null ? entry.orderVersion : -1;
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            LaneCache? cached;
            if (entry != null && laneCache.TryGetValue(pawn, out cached)
                && cached.Version == version && cached.Data != null
                && tick - cached.Tick < 60)
            {
                return cached.Data;
            }

            LaneData lane = new LaneData();
            foreach (string id in WorkOrderService.GetOrder(pawn))
            {
                WorkTypeDef? workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(id);
                if (workType != null)
                {
                    lane.types.Add(workType);
                    lane.ids.Add(id);
                }
            }
            if (entry != null)
            {
                laneCache.Remove(pawn);
                laneCache.Add(pawn, new LaneCache { Version = version, Tick = tick, Data = lane });
            }
            return lane;
        }

        internal static void DrawRowState(Rect rowRect, Pawn pawn)
        {
            if (Find.Selector != null && Find.Selector.IsSelected(pawn))
            {
                Widgets.DrawHighlightSelected(rowRect);
                Widgets.DrawBox(rowRect, 2);
            }
        }
    }
}
