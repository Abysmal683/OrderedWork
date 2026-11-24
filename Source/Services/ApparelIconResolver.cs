using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.Services
{
    internal static class ApparelIconResolver
    {
        public static Texture2D? IconOf(string? defName)
        {
            return DefDatabase<ThingDef>.GetNamedSilentFail(defName)?.uiIcon;
        }
    }
}
