using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Small non-interactive drag preview. The underlying order is committed only
    /// on drop, so a card never shuffles while the pointer moves.
    /// </summary>
    public static class UiInventoryDragGhost
    {
        public static void Draw(Texture2D? icon, string label, Vector2 mouse)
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
    }
}
