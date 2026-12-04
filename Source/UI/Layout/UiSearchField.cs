using UnityEngine;
using RimWorld;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Search field gadget with the shared inset and a placeholder tooltip.
    /// Use this instead of raw Widgets.TextField rectangles in list panels.
    /// </summary>
    public static class UiSearchField
    {
        public static string Draw(Rect rect, string value, string? tooltip = null)
        {
            if (!string.IsNullOrEmpty(tooltip))
            {
                TooltipHandler.TipRegion(rect, tooltip);
            }
            if (Event.current.type == EventType.MouseDown
                && !rect.Contains(Event.current.mousePosition))
            {
                GUI.FocusControl(null);
            }
            if (Event.current.type == EventType.KeyDown
                && UiKeyBindings.IsEvent(Event.current, KeyBindingDefOf.Cancel))
            {
                GUI.FocusControl(null);
                Event.current.Use();
            }
            return Widgets.TextField(rect, value ?? "");
        }
    }
}
