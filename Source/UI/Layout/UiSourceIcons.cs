using System;
using System.Collections.Generic;
using System.Linq;
using OrderedWork.Services;
using UnityEngine;
using Verse;

namespace OrderedWork.UI.Layout
{
    /// <summary>
    /// Right-aligned source icons with a fixed limit and a +N overflow tooltip.
    /// Use beside a label row when several items contribute the same value.
    /// </summary>
    public static class UiSourceIcons
    {
        public static void Draw(Rect rect, IReadOnlyList<string>? sources, int maxVisible = 3, float iconSize = 16f)
        {
            if (sources == null || sources.Count == 0)
            {
                return;
            }

            List<string> unique = sources
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (unique.Count == 0)
            {
                return;
            }

            int visible = Mathf.Min(maxVisible, unique.Count);
            int overflow;
            float overflowWidth;
            while (true)
            {
                overflow = unique.Count - visible;
                overflowWidth = overflow > 0 ? 20f : 0f;
                float needed = visible * (iconSize + 2f) + overflowWidth;
                if (needed <= rect.width || visible <= 1)
                {
                    break;
                }
                visible--;
            }
            float x = rect.xMax - (visible * (iconSize + 2f)) - overflowWidth;
            for (int i = 0; i < visible; i++)
            {
                Texture2D? icon = ApparelIconResolver.IconOf(unique[i]);
                if (icon != null)
                {
                    GUI.DrawTexture(new Rect(x, rect.y + (rect.height - iconSize) / 2f, iconSize, iconSize), icon, ScaleMode.ScaleToFit);
                }
                x += iconSize + 2f;
            }

            if (overflow > 0)
            {
                Widgets.Label(new Rect(rect.xMax - overflowWidth, rect.y, overflowWidth, rect.height),
                    "+" + overflow);
            }

            string tooltip = string.Join("\n", unique);
            TooltipHandler.TipRegion(rect, tooltip);
        }
    }
}
