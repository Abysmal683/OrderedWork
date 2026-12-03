using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;

namespace OrderedWork.Services
{
    internal sealed class EquipmentWorkSession
    {
        public string WorkTypeDefName = "";
        public int StartedTick;
        public readonly List<Apparel> CivilianApparel = new List<Apparel>();
    }

    /// <summary>
    /// B6.B2 session snapshot. This does not move items yet; it records the
    /// civilian clothes that existed when the worktype session began.
    /// </summary>
    internal static class EquipmentWorkSessionTracker
    {
        private static readonly ConditionalWeakTable<Pawn, EquipmentWorkSession> sessions =
            new ConditionalWeakTable<Pawn, EquipmentWorkSession>();

        internal static EquipmentWorkSession? BeginOrContinue(Pawn pawn,
            WorkTypeDef? workType)
        {
            if (pawn?.apparel?.WornApparel == null || workType == null)
            {
                return null;
            }
            if (sessions.TryGetValue(pawn, out EquipmentWorkSession? existing)
                && existing.WorkTypeDefName == workType.defName)
            {
                return existing;
            }

            EquipmentWorkSession session = new EquipmentWorkSession
            {
                WorkTypeDefName = workType.defName,
                StartedTick = Find.TickManager?.TicksGame ?? 0
            };
            foreach (Apparel apparel in pawn.apparel.WornApparel)
            {
                if (apparel != null && !apparel.Destroyed)
                {
                    session.CivilianApparel.Add(apparel);
                }
            }
            sessions.Remove(pawn);
            sessions.Add(pawn, session);
            Log.Message("[OrderedWork][B6] session begin pawn=" + pawn.LabelShort
                + " workType=" + workType.defName
                + " civilian=" + session.CivilianApparel.Count);
            return session;
        }

        internal static bool TryGet(Pawn pawn, out EquipmentWorkSession? session)
        {
            if (pawn != null && sessions.TryGetValue(pawn, out session))
            {
                return true;
            }
            session = null;
            return false;
        }

        internal static void Clear(Pawn pawn)
        {
            if (pawn != null)
            {
                sessions.Remove(pawn);
            }
        }
    }
}
