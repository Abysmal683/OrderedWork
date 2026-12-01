using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>Shared drag visuals: one floating card and one destination slot.</summary>
    public static class UiDragGhost
    {
        public static void DrawFloating(Texture2D? icon, string label, Vector2 mouse)
        {
            Rect card = new Rect(mouse.x + 14f, mouse.y + 14f, 54f, 54f);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.82f);
            Widgets.DrawBoxSolid(card, new Color(0.08f, 0.08f, 0.08f, 0.9f));
            Widgets.DrawBox(card, 2);
            if (icon != null)
            {
                GUI.DrawTexture(card.ContractedBy(5f), icon, ScaleMode.ScaleToFit, true);
            }
            GUI.color = previous;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperCenter;
            Widgets.Label(new Rect(card.x, card.yMax + 2f, card.width, 16f), label);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }

        public static void DrawInsertion(Rect anchor, bool before)
        {
            float y = before ? anchor.y : anchor.yMax;
            Rect slot = new Rect(anchor.x + 4f, y - 3f, Mathf.Max(0f, anchor.width - 8f), 6f);
            Color previous = GUI.color;
            GUI.color = new Color(0.35f, 0.85f, 0.45f, 0.95f);
            Widgets.DrawBoxSolid(slot, GUI.color);
            Widgets.DrawBox(slot, 1);
            GUI.color = previous;
        }

        public static void DrawVerticalInsertion(Rect anchor, bool before)
        {
            float x = before ? anchor.x : anchor.xMax;
            Rect slot = new Rect(x - 3f, anchor.y + 4f, 6f,
                Mathf.Max(0f, anchor.height - 8f));
            Color previous = GUI.color;
            GUI.color = new Color(0.35f, 0.85f, 0.45f, 0.95f);
            Widgets.DrawBoxSolid(slot, GUI.color);
            Widgets.DrawBox(slot, 1);
            GUI.color = previous;
        }

        public static void DrawSlot(Rect rect, bool valid)
        {
            Color previous = GUI.color;
            GUI.color = valid
                ? new Color(0.22f, 0.25f, 0.22f, 0.55f)
                : new Color(0.25f, 0.25f, 0.25f, 0.45f);
            Widgets.DrawBoxSolid(rect, GUI.color);
            GUI.color = valid
                ? new Color(0.92f, 0.92f, 0.92f, 0.95f)
                : new Color(0.55f, 0.55f, 0.55f, 0.9f);
            Widgets.DrawBox(rect, 2);
            GUI.color = previous;
        }
    }
}
