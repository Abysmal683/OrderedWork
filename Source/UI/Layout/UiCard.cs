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
            return Mathf.Max(hasSubLabel ? 40f : 30f, Text.LineHeight * lines + 14f);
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
            bool hovered = interactive
                && (Mouse.IsOver(rect) || rect.Contains(Event.current.mousePosition));
            Color? effectiveOutline = outline;
            if (hovered)
            {
                Widgets.DrawHighlight(rect);
                effectiveOutline ??= UiColors.AvailableHighlight;
            }
            if (effectiveOutline.HasValue)
            {
                Color previous = GUI.color;
                GUI.color = effectiveOutline.Value;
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
            float lineHeight = Text.LineHeight;
            bool twoLines = !string.IsNullOrEmpty(subLabel)
                && content.height >= lineHeight * 2f;
            TextAnchor previousAnchor = Text.Anchor;
            Text.Anchor = TextAnchor.UpperLeft;
            Color? previousLabelColor = null;
            if (labelColor.HasValue)
            {
                previousLabelColor = GUI.color;
                GUI.color = labelColor.Value;
            }
            if (string.IsNullOrEmpty(subLabel))
            {
                float top = content.y + Mathf.Max(0f, (content.height - lineHeight) * 0.5f);
                Widgets.LabelEllipses(new Rect(x, top, textWidth, lineHeight), label);
            }
            else if (twoLines)
            {
                float top = content.y + Mathf.Max(0f, (content.height - lineHeight * 2f) * 0.5f);
                Widgets.LabelEllipses(new Rect(x, top, textWidth, lineHeight), label);
                Widgets.LabelEllipses(new Rect(x, top + lineHeight, textWidth, lineHeight), subLabel);
            }
            else
            {
                // A short row still has to be readable: keep the main label and
                // the secondary text on one line instead of clipping both.
                float top = content.y + Mathf.Max(0f, (content.height - lineHeight) * 0.5f);
                Widgets.LabelEllipses(new Rect(x, top, textWidth, lineHeight),
                    label + " · " + subLabel);
            }
            if (previousLabelColor.HasValue)
            {
                GUI.color = previousLabelColor.Value;
            }
            Text.Anchor = previousAnchor;

            return interactive && Widgets.ButtonInvisible(rect);
        }
    }
}
