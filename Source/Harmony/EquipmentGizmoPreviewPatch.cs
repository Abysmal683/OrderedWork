using System.Linq;
using RimWorld;
using Verse;

namespace OrderedWork.Harmony
{
    [HarmonyLib.HarmonyPatch(typeof(MapInterface),
        "MapInterfaceOnGUI_AfterMainTabs")]
    internal static class EquipmentGizmoPreviewPatch
    {
        [HarmonyLib.HarmonyPostfix]
        private static void Postfix()
        {
            if (EquipmentGizmoPatch.PreviewRadius <= 0f
                || Find.CurrentMap == null)
            {
                return;
            }
            GenDraw.DrawRadiusRing(EquipmentGizmoPatch.PreviewCenter,
                EquipmentGizmoPatch.PreviewRadius);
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
