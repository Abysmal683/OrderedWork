using System.Linq;
using RimWorld;
using Verse;
using UnityEngine;

namespace OrderedWork.Harmony
{
    internal sealed class EquipmentPreviewMapComponent : MapComponent
    {
        public EquipmentPreviewMapComponent(Map map) : base(map)
        {
        }

        public override void MapComponentDraw()
        {
            if (Find.CurrentMap != map)
            {
                return;
            }
            float radius = EquipmentGizmoPatch.PreviewRadius;
            if (radius <= 0f || Find.Selector == null
                || (!EquipmentGizmoPatch.PreviewSticky
                    && EquipmentGizmoPatch.PreviewExpireFrame < Time.frameCount))
            {
                return;
            }
            foreach (Pawn pawn in Find.Selector.SelectedPawns)
            {
                if (pawn != null && pawn.IsColonistPlayerControlled)
                {
                    GenDraw.DrawRadiusRing(pawn.Position, radius);
                }
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Map), nameof(Map.FinalizeInit))]
    internal static class EquipmentPreviewMapComponentPatch
    {
        [HarmonyLib.HarmonyPostfix]
        private static void Postfix(Map __instance)
        {
            if (__instance != null
                && !__instance.components.OfType<EquipmentPreviewMapComponent>().Any())
            {
                __instance.components.Add(new EquipmentPreviewMapComponent(__instance));
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(FloatMenu), "PostClose")]
    internal static class EquipmentGizmoPreviewClosePatch
    {
        [HarmonyLib.HarmonyPostfix]
        private static void Postfix()
        {
            EquipmentGizmoPatch.PreviewRadius = -1f;
            EquipmentGizmoPatch.PreviewSticky = false;
            EquipmentGizmoPatch.PreviewExpireFrame = 0;
        }
    }
}
