using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Single action-button implementation.
    /// Enabled: vanilla atlas and label.
    /// Disabled: the native button is tinted dark and keeps its native centered label.
    /// </summary>
    public static class UiButtonBar
    {
        public static bool ButtonEllipsis(Rect rect, string label, bool enabled = true,
            string? tooltip = null, Color? tint = null)
        {
            string shown = Ellipsize(label, Mathf.Max(0f, rect.width - 10f));
            string? fullTooltip = shown == label
                ? tooltip
                : string.IsNullOrEmpty(tooltip) ? label : tooltip + "\n" + label;
            return Button(rect, shown, enabled, fullTooltip, tint);
        }

        private static string Ellipsize(string label, float width)
        {
            if (string.IsNullOrEmpty(label) || width <= 0f)
            {
                return "";
            }
            if (Text.CalcSize(label).x <= width)
            {
                return label;
            }
            const string ellipsis = "...";
            if (Text.CalcSize(ellipsis).x > width)
            {
                return "";
            }
            for (int length = label.Length - 1; length > 0; length--)
            {
                string candidate = label.Substring(0, length) + ellipsis;
                if (Text.CalcSize(candidate).x <= width)
                {
                    return candidate;
                }
            }
            return ellipsis;
        }

        public static bool Button(Rect rect, string label, bool enabled = true, string? tooltip = null,
            Color? tint = null)
        {
            if (!string.IsNullOrEmpty(tooltip))
            {
                TooltipHandler.TipRegion(rect, tooltip);
            }

            if (enabled)
            {
                if (!tint.HasValue)
                {
                    return Widgets.ButtonText(rect, label, true, true, true);
                }
                Color previous = GUI.color;
                GUI.color = tint.Value;
                bool clicked = Widgets.ButtonText(rect, label, true, true, true);
                GUI.color = previous;
                return clicked;
            }

            Color previousColor = GUI.color;
            GUI.color = new Color(0.55f, 0.55f, 0.55f, 0.70f);
            Widgets.ButtonText(rect, label, true, true, true);
            GUI.color = previousColor;
            return false;
        }
    }
}
