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
                || Find.CurrentMap == null
                || Find.WindowStack == null
                || !Find.WindowStack.Windows.OfType<FloatMenu>().Any())
            {
                return;
            }
            GenDraw.DrawRadiusRing(EquipmentGizmoPatch.PreviewCenter,
                EquipmentGizmoPatch.PreviewRadius);
        }
    }
}