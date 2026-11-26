using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Localization;
using OrderedWork.Services;
using OrderedWork.UI.Layout;
using RimWorld;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    /// <summary>
    /// Static mannequin preview for the Detail pane. Plan D uses the game's
    /// ApparelGraphicRecordGetter with a static Apparel (no Pawn); Plan A falls
    /// back to the worn texture via GraphicDatabase; the last fallback is the icon.
    /// </summary>
    internal static class EquipmentMannequinPreview
    {
        private const float HeadHorizontalNudge = 0.04f;
        private static Graphic? bodyGraphic;
        private static Graphic? headGraphic;
        private static Vector2 listScroll;
        private static readonly object listScrollOwner = new object();

        public static void Draw(Rect area, EquipmentEffectivePlan? plan, EquipmentCatalogSnapshot? catalog)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                T("OrderedWork.Equipment.Metadata.MannequinPreview", "Preview · Human body · no stock"));
            Rect content = new Rect(area.x, area.y + 22f, area.width, Mathf.Max(0f, area.height - 22f));
            Rect[] cols = UiFlex.Columns(content, 8f, 0.55f, 0.45f);
            DrawBody(cols[0], plan);
            DrawList(cols[1], plan);
        }

        private static void DrawBody(Rect area, EquipmentEffectivePlan? plan)
        {
            Graphic? body = BodyGraphic();
            Vector2 bodyDraw = body?.drawSize ?? new Vector2(1.5f, 1.5f);
            float pixelsPerCell = Mathf.Min(
                area.width / Mathf.Max(0.1f, bodyDraw.x),
                area.height / Mathf.Max(0.1f, bodyDraw.y)) * 0.82f;
            Vector2 center = new Vector2(area.center.x, area.y + area.height * 0.5f);
            Vector3 bodyOffset = body?.DrawOffset(Rot4.South) ?? Vector3.zero;
            Vector2 bodyCenter = new Vector2(
                center.x + bodyOffset.x * pixelsPerCell,
                center.y - bodyOffset.y * pixelsPerCell);
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            List<EquipmentEffectivePlan.Item> visible = plan == null
                ? new List<EquipmentEffectivePlan.Item>()
                : plan.Items
                    .Where(HasBodyVisual)
                    .OrderBy(LayerOrder)
                    .ThenBy(BodyPartOrder)
                    .ToList();

            if (plan != null)
            {
                foreach (EquipmentEffectivePlan.Item item in visible.Where(IsBackUtility))
                {
                    EquipmentEffectivePlan.MannequinPiece piece = plan.GetMannequinPiece(item, BodyTypeDefOf.Male);
                    if (piece.Graphic != null)
                    {
                        DrawGraphic(RectForApparel(piece.Graphic, item, center, pixelsPerCell), piece.Graphic);
                    }
                }
            }

            if (body != null)
            {
                DrawGraphic(RectForGraphic(body, bodyCenter, pixelsPerCell), body);
            }
            else
            {
                DrawFallbackBody(new Rect(
                    bodyCenter.x - bodyDraw.x * pixelsPerCell * 0.5f,
                    bodyCenter.y - bodyDraw.y * pixelsPerCell * 0.5f,
                    bodyDraw.x * pixelsPerCell,
                    bodyDraw.y * pixelsPerCell));
            }

            if (plan != null)
            {
                foreach (EquipmentEffectivePlan.Item item in visible.Where(item => !IsHeadApparel(item) && !IsBackUtility(item)))
                {
                    EquipmentEffectivePlan.MannequinPiece piece = plan.GetMannequinPiece(item, BodyTypeDefOf.Male);
                    if (piece.Graphic != null)
                    {
                        DrawGraphic(RectForApparel(piece.Graphic, item, center, pixelsPerCell), piece.Graphic);
                    }
                }
            }

            Graphic? head = HeadGraphic();
            Vector2 headCenter = center;
            if (head != null)
            {
                Vector2 headOffset = BodyTypeDefOf.Male.headOffset;
                headCenter = new Vector2(
                    bodyCenter.x + headOffset.x * pixelsPerCell
                        + bodyDraw.x * pixelsPerCell * HeadHorizontalNudge,
                    bodyCenter.y - headOffset.y * pixelsPerCell + bodyDraw.y * pixelsPerCell * 0.045f);
                DrawGraphic(RectForGraphic(head, headCenter, pixelsPerCell), head);
            }

            if (plan != null)
            {
                foreach (EquipmentEffectivePlan.Item item in visible.Where(IsHeadApparel))
                {
                    EquipmentEffectivePlan.MannequinPiece piece = plan.GetMannequinPiece(item, BodyTypeDefOf.Male);
                    if (piece.Graphic != null)
                    {
                        DrawGraphic(RectForApparel(piece.Graphic, item, headCenter, pixelsPerCell), piece.Graphic);
                    }
                }
            }
        }

        private static Rect RectForGraphic(Graphic graphic, Vector2 center, float pixelsPerCell)
        {
            Vector2 size = graphic.drawSize * pixelsPerCell;
            Vector3 offset = graphic.DrawOffset(Rot4.South);
            return new Rect(
                center.x - size.x * 0.5f + offset.x * pixelsPerCell,
                center.y - size.y * 0.5f - offset.y * pixelsPerCell,
                size.x,
                size.y);
        }

        private static Rect RectForApparel(Graphic graphic, EquipmentEffectivePlan.Item item, Vector2 center,
            float pixelsPerCell)
        {
            Vector2 scale = Vector2.one;
            Vector2 offset = Vector2.zero;
            WornGraphicData? data = item.Def.apparel?.wornGraphicData;
            if (data?.south != null)
            {
                WornGraphicDirectionData south = data.south;
                offset += south.offset;
                if (south.scale.HasValue)
                {
                    scale = south.scale.Value;
                }
                WornGraphicBodyTypeData male = south.male;
                offset += male.offset;
                if (male.scale.HasValue)
                {
                    scale = male.scale.Value;
                }
            }

            Vector2 size = graphic.drawSize * pixelsPerCell * scale;
            Vector3 drawOffset = graphic.DrawOffset(Rot4.South);
            return new Rect(
                center.x - size.x * 0.5f + (offset.x + drawOffset.x) * pixelsPerCell,
                center.y - size.y * 0.5f - (offset.y + drawOffset.y) * pixelsPerCell,
                size.x,
                size.y);
        }

        private static readonly HashSet<string> VisibleBodyGroups =
            new HashSet<string>(StringComparer.Ordinal)
            {
                "Head", "FullHead", "UpperHead", "Neck", "Torso", "Shoulders", "Arms", "Legs"
            };

        private static bool HasBodyVisual(EquipmentEffectivePlan.Item item)
        {
            if (IsUtilityOnly(item))
            {
                return false;
            }

            if (IsBackUtility(item))
            {
                return true;
            }

            List<BodyPartGroupDef>? groups = item.Def.apparel?.bodyPartGroups;
            if (groups == null || groups.Count == 0)
            {
                return false;
            }

            foreach (BodyPartGroupDef group in groups)
            {
                if (group != null && VisibleBodyGroups.Contains(group.defName))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsBackUtility(EquipmentEffectivePlan.Item item)
        {
            if (IsUtilityOnly(item))
            {
                return false;
            }

            WornGraphicData? data = item.Def.apparel?.wornGraphicData;
            if (data != null && data.renderUtilityAsPack)
            {
                return true;
            }

            List<ApparelLayerDef>? layers = item.Def.apparel?.layers;
            return layers != null &&
                layers.Any(layer => layer != null && layer.defName == "Belt");
        }

        private static bool IsHeadApparel(EquipmentEffectivePlan.Item item)
        {
            List<BodyPartGroupDef>? groups = item.Def.apparel?.bodyPartGroups;
            if (groups == null)
            {
                return false;
            }

            foreach (BodyPartGroupDef group in groups)
            {
                if (group == null)
                {
                    continue;
                }

                if (group.defName == "Head" ||
                    group.defName == "FullHead" ||
                    group.defName == "UpperHead")
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsUtilityOnly(EquipmentEffectivePlan.Item item)
        {
            if (item.Def.defName.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (item.Def.comps != null)
            {
                foreach (CompProperties comp in item.Def.comps)
                {
                    if (comp != null &&
                        comp.GetType().Name.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static Graphic? HeadGraphic()
        {
            if (headGraphic != null)
            {
                return headGraphic;
            }

            try
            {
                HeadTypeDef? head = DefDatabase<HeadTypeDef>.AllDefsListForReading
                    .Where(value => value != null &&
                        !string.IsNullOrWhiteSpace(value.graphicPath) &&
                        value.gender == Gender.Male)
                    .OrderBy(value => value.defName, StringComparer.Ordinal)
                    .FirstOrDefault();
                if (head != null)
                {
                    BodyTypeDef body = BodyTypeDefOf.Male;
                    headGraphic = GraphicDatabase.Get<Graphic_Multi>(head.graphicPath,
                        ShaderDatabase.CutoutComplexUI, body.bodyGraphicScale, new Color(0.58f, 0.58f, 0.61f));
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Ordered Work] Mannequin head graphic failed: " + ex.Message, 77234);
                headGraphic = null;
            }
            return headGraphic;
        }

        private static void DrawFallbackBody(Rect bodyRect)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0.55f, 0.55f, 0.58f, 1f);
            float width = bodyRect.width;
            Widgets.DrawBoxSolid(new Rect(bodyRect.center.x - width * 0.28f,
                bodyRect.y + bodyRect.height * 0.2f, width * 0.56f, bodyRect.height * 0.45f), GUI.color);
            Widgets.DrawBoxSolid(new Rect(bodyRect.center.x - width * 0.36f,
                bodyRect.y + bodyRect.height * 0.22f, width * 0.10f, bodyRect.height * 0.34f), GUI.color);
            Widgets.DrawBoxSolid(new Rect(bodyRect.center.x + width * 0.26f,
                bodyRect.y + bodyRect.height * 0.22f, width * 0.10f, bodyRect.height * 0.34f), GUI.color);
            Widgets.DrawBoxSolid(new Rect(bodyRect.center.x - width * 0.24f,
                bodyRect.y + bodyRect.height * 0.65f, width * 0.16f, bodyRect.height * 0.32f), GUI.color);
            Widgets.DrawBoxSolid(new Rect(bodyRect.center.x + width * 0.08f,
                bodyRect.y + bodyRect.height * 0.65f, width * 0.16f, bodyRect.height * 0.32f), GUI.color);
            GUI.color = previous;
        }

        private static Graphic? BodyGraphic()
        {
            if (bodyGraphic != null)
            {
                return bodyGraphic;
            }

            try
            {
                BodyTypeDef body = BodyTypeDefOf.Male;
                bodyGraphic = GraphicDatabase.Get<Graphic_Multi>(body.bodyNakedGraphicPath,
                    ShaderDatabase.CutoutComplexUI, body.bodyGraphicScale, new Color(0.56f, 0.56f, 0.6f));
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Ordered Work] Mannequin body graphic failed: " + ex.Message, 77233);
                bodyGraphic = null;
            }
            return bodyGraphic;
        }

        private static void DrawGraphic(Rect rect, Graphic graphic)
        {
            Material? material = graphic.MatSouth ?? graphic.MatSingle;
            if (material?.mainTexture == null)
            {
                return;
            }

            Rect source = new Rect(
                material.mainTextureOffset.x,
                material.mainTextureOffset.y,
                material.mainTextureScale.x,
                material.mainTextureScale.y);
            Graphics.DrawTexture(rect, material.mainTexture, source, 0, 0, 0, 0, Color.white, material);
        }

        private static float BodyPartY(EquipmentEffectivePlan.Item item)
        {
            BodyPartGroupDef? first = item.Def.apparel?.bodyPartGroups?.FirstOrDefault();
            string name = first?.defName ?? "";
            if (name.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.08f;
            }
            if (name.IndexOf("Neck", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.16f;
            }
            if (name.IndexOf("Shoulder", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.22f;
            }
            if (name.IndexOf("Arm", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.3f;
            }
            if (name.IndexOf("Torso", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.34f;
            }
            if (name.IndexOf("Leg", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.62f;
            }
            if (name.IndexOf("Foot", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0.86f;
            }
            return 0.4f;
        }

        private static int LayerOrder(EquipmentEffectivePlan.Item item)
        {
            float baseLayer = item.Def.apparel?.layers?.Max(layer => layer.drawOrder) ?? 0f;
            Verse.DrawData? data = item.Def.apparel?.drawData;
            if (data != null)
            {
                return (int)data.LayerForRot(Rot4.South, baseLayer);
            }

            return (int)baseLayer;
        }

        private static int BodyPartOrder(EquipmentEffectivePlan.Item item)
        {
            return (int)(BodyPartY(item) * 100f);
        }

        private static void DrawList(Rect area, EquipmentEffectivePlan? plan)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                T("OrderedWork.Equipment.Metadata.MannequinItems", "Dressed as"));
            if (plan == null || plan.Items.Count == 0)
            {
                Widgets.Label(new Rect(area.x, area.y + 24f, area.width, 20f),
                    T("OrderedWork.Equipment.Metadata.MannequinEmpty", "No selected apparel."));
                return;
            }

            bool hasHoles = plan.Analysis.Holes.Count > 0;
            float footer = hasHoles ? 20f : 0f;
            Rect listRect = new Rect(area.x, area.y + 22f, area.width, Mathf.Max(0f, area.height - 22f - footer));
            List<EquipmentEffectivePlan.Item> items = plan.Items
                .OrderBy(LayerOrder)
                .ThenBy(BodyPartOrder)
                .ToList();
            const float rowHeight = 36f;
            float contentHeight = Mathf.Max(listRect.height, items.Count * (rowHeight + 4f) + 4f);
            UiScrollPane.Draw(listRect, ref listScroll, contentHeight, listScrollOwner, delegate(Rect view)
            {
                UiRows rows = new UiRows(view, rowHeight, 4f);
                foreach (EquipmentEffectivePlan.Item item in items)
                {
                    DrawListRow(rows.Next(), item, plan);
                }
            }, true, Mathf.Max(listRect.width, 120f));

            if (hasHoles)
            {
                Widgets.Label(new Rect(area.x, area.yMax - 18f, area.width, 18f),
                    T("OrderedWork.Equipment.Editor.SetHoles", "Holes") + ": " + plan.Analysis.Holes.Count);
            }
        }

        private static void DrawListRow(Rect row, EquipmentEffectivePlan.Item item, EquipmentEffectivePlan plan)
        {
            EquipmentPieceColor color = EquipmentPieceColor.Gray;
            if (plan.Analysis.PieceStates.TryGetValue(item.DefName, out EquipmentPieceState? state) && state != null)
            {
                color = state.Color;
            }

            Color fill = color == EquipmentPieceColor.Green
                ? UiColors.PreviewFill
                : color == EquipmentPieceColor.Blue
                    ? UiColors.CompareBlueFill
                    : UiColors.Card;
            Widgets.DrawBoxSolid(row, fill);
            if (item.Def.uiIcon != null)
            {
                GUI.DrawTexture(new Rect(row.x + 3f, row.y + 5f, 24f, 24f), item.Def.uiIcon,
                    ScaleMode.ScaleToFit, true);
            }

            GameFont previousFont = Text.Font;
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(row.x + 32f, row.y + 1f, Mathf.Max(0f, row.width - 36f), 18f),
                item.Def.LabelCap.ToString());
            if (item.Def.apparel?.layers != null)
            {
                Text.Font = GameFont.Tiny;
                string layers = string.Join("/", item.Def.apparel.layers
                    .Select(layer => layer.LabelCap.ToString()));
                if (!HasBodyVisual(item))
                {
                    layers += " · " + T("OrderedWork.Equipment.Metadata.MannequinIconOnly", "icon only");
                }
                Widgets.Label(new Rect(row.x + 32f, row.y + 17f, Mathf.Max(0f, row.width - 36f), 16f), layers);
            }
            Text.Font = previousFont;
        }

        private static string T(string key, string fallback)
        {
            return OrderedWorkText.T(key, fallback);
        }
    }
}
