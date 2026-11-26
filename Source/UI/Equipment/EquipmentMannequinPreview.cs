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
        private const float BodyAspect = 0.5f;
        private static Graphic? bodyGraphic;
        private static Graphic? headGraphic;
        private static Vector2 listScroll;
        private static readonly object listScrollOwner = new object();

        public static void Draw(Rect area, EquipmentEffectivePlan? plan, EquipmentCatalogSnapshot? catalog)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                T("OrderedWork.Equipment.Metadata.MannequinPreview", "Preview · Human body · no stock"));
            if (plan == null || plan.Items.Count == 0)
            {
                Widgets.Label(new Rect(area.x, area.y + 26f, area.width, 20f),
                    T("OrderedWork.Equipment.Metadata.MannequinEmpty", "No selected apparel."));
                return;
            }

            Rect content = new Rect(area.x, area.y + 22f, area.width, Mathf.Max(0f, area.height - 22f));
            Rect[] cols = UiFlex.Columns(content, 8f, 0.55f, 0.45f);
            DrawBody(cols[0], plan);
            DrawList(cols[1], plan);
        }

        private static void DrawBody(Rect area, EquipmentEffectivePlan plan)
        {
            Graphic? body = BodyGraphic();
            float aspect = body != null ? GraphicAspect(body, BodyAspect) : BodyAspect;
            float height = Mathf.Max(80f, area.height - 8f);
            float width = height * aspect;
            if (width > area.width - 8f)
            {
                width = Mathf.Max(60f, area.width - 8f);
                height = width / aspect;
            }
            Rect bodyRect = new Rect(area.center.x - width / 2f, area.y + 4f, width, height);
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            if (body != null)
            {
                DrawGraphic(bodyRect, body);
            }
            else
            {
                DrawFallbackBody(bodyRect);
            }

            Graphic? head = HeadGraphic();
            if (head != null)
            {
                DrawGraphic(bodyRect, head);
            }

            foreach (EquipmentEffectivePlan.Item item in plan.Items
                .OrderBy(LayerOrder)
                .ThenBy(BodyPartOrder))
            {
                EquipmentEffectivePlan.MannequinPiece piece = plan.GetMannequinPiece(item, BodyTypeDefOf.Male);
                if (piece.Graphic != null)
                {
                    DrawGraphic(bodyRect, piece.Graphic);
                }
                else if (piece.Icon != null)
                {
                    DrawIconAtBodyPart(bodyRect, item, piece.Icon);
                }
            }
        }

        private static float GraphicAspect(Graphic graphic, float fallback)
        {
            Material? material = graphic.MatSouth ?? graphic.MatSingle;
            if (material?.mainTexture == null)
            {
                return fallback;
            }

            float width = material.mainTexture.width * Mathf.Abs(material.mainTextureScale.x);
            float height = material.mainTexture.height * Mathf.Abs(material.mainTextureScale.y);
            return height > 0f ? width / height : fallback;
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

        private static void DrawIconAtBodyPart(Rect bodyRect, EquipmentEffectivePlan.Item item, Texture2D icon)
        {
            float y = BodyPartY(item);
            Rect rect = new Rect(bodyRect.center.x - 12f, bodyRect.y + bodyRect.height * y, 24f, 24f);
            GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit, true);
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
            return item.Def.apparel?.layers?.Max(layer => layer.drawOrder) ?? 0;
        }

        private static int BodyPartOrder(EquipmentEffectivePlan.Item item)
        {
            return (int)(BodyPartY(item) * 100f);
        }

        private static void DrawList(Rect area, EquipmentEffectivePlan plan)
        {
            Widgets.Label(new Rect(area.x, area.y, area.width, 20f),
                T("OrderedWork.Equipment.Metadata.MannequinItems", "Dressed as"));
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
