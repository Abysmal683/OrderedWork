using System.Linq;
using OrderedWork.Data;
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
            if (OrderedWorkMod.Settings?.equipmentDebugSearchAreas == true)
            {
                OrderedWorkGameComponent? component = OrderedWorkGameComponent.GetOrCreate();
                if (component?.entries != null)
                {
                    Color workColor = new Color(0.2f, 1f, 0.35f, 0.75f);
                    Color dressingColor = new Color(0.4f, 0.9f, 0.55f, 0.6f);
                    foreach (PawnWorkOrder entry in component.entries)
                    {
                        if (entry?.equipmentDebugValid != true
                            || entry.pawn?.Map != map
                            || Find.Selector == null
                            || !Find.Selector.IsSelected(entry.pawn))
                        {
                            continue;
                        }
                        GenDraw.DrawRadiusRing(entry.equipmentDebugCenter,
                            entry.equipmentDebugRadius, workColor);
                        if (entry.equipmentDebugSecondValid)
                        {
                            GenDraw.DrawRadiusRing(entry.equipmentDebugSecondCenter,
                                entry.equipmentDebugRadius, workColor);
                        }
                    }
                }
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
