using System.Collections.Generic;
using System.Linq;
using OrderedWork.Data;
using OrderedWork.Services;
using RimWorld;
using Verse;
using UnityEngine;

namespace OrderedWork.Harmony
{
    internal sealed class EquipmentPreviewMapComponent : MapComponent
    {
        private sealed class AnchorAreaCache
        {
            public int Radius;
            public List<IntVec3> Cells = new List<IntVec3>();
        }

        private readonly Dictionary<int, AnchorAreaCache> anchorAreas =
            new Dictionary<int, AnchorAreaCache>();
        private HashSet<Thing> conflictingAnchors = new HashSet<Thing>();
        private int anchorCacheTick = -99999;
        private const int AnchorCacheTicks = 250;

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
                        if (EquipmentSearchDebug.TryGet(entry.pawn,
                            out List<AreaCenter> areas))
                        {
                            foreach (AreaCenter area in areas)
                            {
                                GenDraw.DrawRadiusRing(area.Cell, area.Radius,
                                    workColor);
                            }
                        }
                        else
                        {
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
            }
            DrawAnchorAreas();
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

        private void DrawAnchorAreas()
        {
            if (Find.Selector == null)
            {
                return;
            }
            int tick = Find.TickManager?.TicksGame ?? 0;
            if (tick - anchorCacheTick >= AnchorCacheTicks
                || tick < anchorCacheTick)
            {
                anchorCacheTick = tick;
                anchorAreas.Clear();
                conflictingAnchors = new HashSet<Thing>(
                    DressingAnchorService.FindOverlappingAnchors());
            }

            List<Thing> anchors = DressingAnchorService.FindAnchors(map);
            foreach (Thing anchor in anchors)
            {
                if (anchor?.Map != map || !Find.Selector.IsSelected(anchor))
                {
                    continue;
                }
                int radius = DressingAnchorService.RadiusFor(anchor);
                if (!anchorAreas.TryGetValue(anchor.thingIDNumber, out AnchorAreaCache? cache)
                    || cache == null
                    || cache.Radius != radius)
                {
                    cache = new AnchorAreaCache { Radius = radius };
                    cache.Cells = WallAwareArea.Build(map,
                            new[] { AnchorCenter(anchor) }, radius)
                        .ToList();
                    anchorAreas[anchor.thingIDNumber] = cache;
                }
                if (cache.Cells.Count == 0)
                {
                    continue;
                }

                Color color = conflictingAnchors.Contains(anchor)
                    ? new Color(1f, 0.35f, 0.15f, 0.7f)
                    : new Color(0.35f, 1f, 0.55f, 0.55f);
                GenDraw.DrawFieldEdges(cache.Cells, color, null, null, 2900);
            }
        }

        private static IntVec3 AnchorCenter(Thing anchor)
        {
            return anchor.InteractionCell.IsValid
                ? anchor.InteractionCell
                : anchor.Position;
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
