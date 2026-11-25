using System;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Shared visual frame for editor modules: background, border and inner padding.
    /// Keeps module spacing and colors out of individual draw methods.
    /// </summary>
    public static class UiPanel
    {
        public const float Padding = 6f;

        public static void Draw(Rect outer, Color background, Action<Rect> body)
        {
            Color previous = GUI.color;
            GUI.color = Color.white;
            Widgets.DrawBoxSolid(outer, background);
            Widgets.DrawBox(outer, 1);
            GUI.color = previous;
            Rect content = UiInset.All(outer, Padding);
            if (content.width > 0f && content.height > 0f)
            {
                body?.Invoke(content);
            }
        }
    }
}
