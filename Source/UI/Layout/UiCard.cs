using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Selectable card used by the equipment cells, candidate rows and set rows.
    /// Centralizes card colors, insets, icon placement and click handling.
    /// </summary>
    public static class UiCard
    {
        public static float RowHeight(bool hasSubLabel)
        {
            Text.Font = GameFont.Small;
            float lines = hasSubLabel ? 2f : 1f;
            return Mathf.Max(hasSubLabel ? 36f : 28f, Text.LineHeight * lines + 12f);
        }
        public static bool Draw(
            Rect rect,
            string label,
            string? subLabel = null,
            bool selected = false,
            Texture2D? icon = null,
            string? tooltip = null,
            Color? outline = null,
            Color? fill = null,
            bool interactive = true,
            Color? labelColor = null)
        {
            Widgets.DrawBoxSolid(rect, fill ?? (selected ? UiColors.CardSelected : UiColors.Card));
            Widgets.DrawBox(rect, selected ? 2 : 1);
            if (outline.HasValue)
            {
                Color previous = GUI.color;
                GUI.color = outline.Value;
                Widgets.DrawBox(rect, 2);
                GUI.color = previous;
            }
            if (!string.IsNullOrEmpty(tooltip))
            {
                TooltipHandler.TipRegion(rect, tooltip);
            }

            Rect content = UiInset.All(rect, 6f);
            float x = content.x;
            if (icon != null)
            {
                float iconSize = Mathf.Min(content.height - 4f, 28f);
                GUI.DrawTexture(new Rect(content.x, content.y + (content.height - iconSize) / 2f, iconSize, iconSize), icon);
                x += iconSize + 6f;
            }

            float textWidth = Mathf.Max(0f, content.xMax - x);
            bool twoLines = !string.IsNullOrEmpty(subLabel)
                && content.height >= Text.LineHeight * 2f + 2f;
            Color? previousLabelColor = null;
            if (labelColor.HasValue)
            {
                previousLabelColor = GUI.color;
                GUI.color = labelColor.Value;
            }
            if (string.IsNullOrEmpty(subLabel))
            {
                Widgets.LabelEllipses(new Rect(x, content.y, textWidth, content.height), label);
            }
            else if (twoLines)
            {
                Widgets.LabelEllipses(new Rect(x, content.y, textWidth, content.height / 2f), label);
                Widgets.LabelEllipses(new Rect(x, content.y + content.height / 2f, textWidth, content.height / 2f), subLabel);
            }
            else
            {
                // A short row still has to be readable: keep the main label on one
                // line and move the secondary text to the tooltip.
                Widgets.LabelEllipses(new Rect(x, content.y, textWidth, content.height),
                    label + " · " + subLabel);
            }
            if (previousLabelColor.HasValue)
            {
                GUI.color = previousLabelColor.Value;
            }

            return interactive && Widgets.ButtonInvisible(rect);
        }
    }
}
