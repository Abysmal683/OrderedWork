using System.Linq;
using RimWorld;
using Verse;

namespace OrderedWork.Harmony
{
    internal sealed class EquipmentPreviewMapComponent : MapComponent
    {
        public EquipmentPreviewMapComponent(Map map) : base(map)
        {
        }

        public override void MapComponentOnGUI()
        {
            if (Find.CurrentMap != map
                || EquipmentGizmoPatch.PreviewRadius <= 0f)
            {
                return;
            }
            GenDraw.DrawRadiusRing(EquipmentGizmoPatch.PreviewCenter,
                EquipmentGizmoPatch.PreviewRadius);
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
        }
    }
}
