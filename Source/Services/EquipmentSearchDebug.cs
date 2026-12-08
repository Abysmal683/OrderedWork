using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Verse;

namespace OrderedWork.Services
{
    internal static class EquipmentSearchDebug
    {
        private sealed class Entry
        {
            public List<AreaCenter> Areas = new List<AreaCenter>();
        }

        private static readonly ConditionalWeakTable<Pawn, Entry> entries =
            new ConditionalWeakTable<Pawn, Entry>();

        internal static void Set(Pawn pawn, IReadOnlyList<AreaCenter> areas)
        {
            if (pawn == null || areas == null)
            {
                return;
            }
            Entry entry = entries.GetOrCreateValue(pawn);
            entry.Areas.Clear();
            entry.Areas.AddRange(areas);
        }

        internal static bool TryGet(Pawn pawn, out List<AreaCenter> areas)
        {
            areas = new List<AreaCenter>();
            if (pawn == null || !entries.TryGetValue(pawn, out Entry? entry))
            {
                return false;
            }
            areas.AddRange(entry.Areas);
            return areas.Count > 0;
        }
    }
}
